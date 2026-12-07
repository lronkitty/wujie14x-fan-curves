from dataclasses import dataclass
from pathlib import Path
import tomllib


@dataclass(frozen=True)
class Point:
    up: int | None
    down: int | None
    duty: int


@dataclass(frozen=True)
class Anchor:
    temperature: int
    duty: int


def stop_transition(points: list[Point]) -> tuple[int, int, int] | None:
    if points[0].duty != 0:
        return None
    for index, point in enumerate(points[1:], 1):
        if point.duty > 0:
            return points[index - 1].down, point.up, point.duty
    return None


def suggested_anchors(points: list[Point], error: float = 2.0) -> list[Anchor]:
    candidates = []
    has_start = stop_transition(points) is not None
    for point in points:
        if has_start and point.duty == 0:
            continue
        if point.up is not None and (not candidates or point.duty > candidates[-1].duty):
            anchor = Anchor(max(1, point.up), point.duty)
            if candidates and candidates[-1].temperature == anchor.temperature:
                candidates[-1] = anchor
            else:
                candidates.append(anchor)

    def simplify(segment):
        if len(segment) < 3:
            return segment
        start, end = segment[0], segment[-1]
        differences = [abs(point.duty - interpolated(start, end, point.temperature)) for point in segment[1:-1]]
        middle = differences.index(max(differences)) + 1
        if differences[middle - 1] <= error:
            return [start, end]
        return simplify(segment[:middle + 1])[:-1] + simplify(segment[middle:])

    return simplify(candidates)


def interpolated(left: Anchor, right: Anchor, temperature: int) -> float:
    return left.duty + (right.duty - left.duty) * (temperature - left.temperature) / (right.temperature - left.temperature)


def fit_curve(anchors: list[Anchor], hysteresis: int, idle_duty: int = 0, *, stop_below: int | None = None) -> list[Point]:
    if (not 1 <= len(anchors) <= 15 or type(hysteresis) is not int or not 1 <= hysteresis <= 254 or not 0 <= idle_duty <= 100
            or any(type(anchor.temperature) is not int or type(anchor.duty) is not int
                   or not 1 <= anchor.temperature <= 254 or not 0 <= anchor.duty <= 100 for anchor in anchors)
            or any(left.temperature >= right.temperature or left.duty >= right.duty for left, right in zip(anchors, anchors[1:]))
            or anchors[0].duty < idle_duty):
        raise ValueError("控制点的温度和占空比都必须严格递增。")

    # A 0% anchor represents stopped, so interpolation starts at the first running point.
    if idle_duty == 0 and len(anchors) > 1 and anchors[0].duty == 0:
        anchors = anchors[1:]

    # Keep all user anchors. Split the widest intervals until the EC's 15 transitions are filled.
    temperatures = [anchor.temperature for anchor in anchors]
    while len(temperatures) < 15:
        width, index = max(((right - left, -index) for index, (left, right) in enumerate(zip(temperatures, temperatures[1:]))), default=(0, 0))
        index = -index
        if width > 1:
            temperatures.insert(index + 1, temperatures[index] + width // 2)
        elif temperatures[-1] < 254:
            temperatures.append(temperatures[-1] + 1)
        else:
            temperatures.insert(0, temperatures[0] - 1)

    duty_values = [idle_duty]
    segment = 0
    for temperature in temperatures:
        while segment + 1 < len(anchors) - 1 and temperature > anchors[segment + 1].temperature:
            segment += 1
        if temperature < anchors[0].temperature:
            duty = idle_duty
        elif temperature >= anchors[-1].temperature:
            duty = anchors[-1].duty
        else:
            left, right = anchors[segment], anchors[segment + 1]
            duty = round(interpolated(left, right, temperature))
            if temperature < right.temperature and left.duty < right.duty:
                duty = min(duty, right.duty - 1)
        duty_values.append(duty)

    downs = []
    first_running = next((i for i, duty in enumerate(duty_values[1:]) if duty > 0), None)
    boundary = first_running if idle_duty == 0 and stop_below is not None else None
    if boundary is not None and not boundary <= stop_below < temperatures[boundary]:
        raise ValueError("停转温度必须低于起转温度，并给前面的档位留出空间。")
    for index, temperature in enumerate(temperatures):
        previous = downs[-1] + 1 if downs else 0
        down = max(previous, temperature - hysteresis)
        if boundary is not None and index <= boundary:
            limit = stop_below - (boundary - index)
            down = limit if index == boundary else min(down, limit)
        downs.append(down)
    points = [Point(up, down, duty) for up, down, duty in zip([None] + temperatures, downs + [None], duty_values)]
    validate(points, "拟合曲线")
    return points


def validate(points: list[Point], name: str) -> None:
    if len(points) != 16:
        raise ValueError(f"{name}需要 16 个点。")
    for index, point in enumerate(points):
        for key, absent in (("up", index == 0), ("down", index == 15)):
            value = getattr(point, key)
            valid = value is None if absent else type(value) is int and 0 <= value <= 254
            if not valid:
                raise ValueError(f"{name}第 {index + 1} 点的温度字段无效。")
        if type(point.duty) is not int or not 0 <= point.duty <= 100:
            raise ValueError(f"{name}第 {index + 1} 点的占空比应为 0–100%。")
        if index:
            previous = points[index - 1]
            if (previous.up is not None and point.up <= previous.up
                    or point.down is not None and point.down <= previous.down
                    or point.duty < previous.duty or previous.down >= point.up):
                raise ValueError(f"{name}第 {index + 1} 点未保持升降温顺序、回滞或占空比顺序。")


def load_profile(path: Path) -> tuple[list[Point], list[Point]]:
    with path.open("rb") as file:
        profile = tomllib.load(file)
    return profile_curves(profile)


def profile_curves(profile) -> tuple[list[Point], list[Point]]:
    curves = []
    for key, label in (("main", "主风扇"), ("second", "第二风扇")):
        try:
            points = [Point(point.get("up"), point.get("down"), point["duty"])
                      for point in profile[key]["levels"]]
        except (KeyError, TypeError, AttributeError) as error:
            raise ValueError(f"配置文件缺少有效的 [{key}] 曲线。") from error
        validate(points, label)
        curves.append(points)
    return curves[0], curves[1]


def load_editable(path: Path):
    with path.open("rb") as file:
        return editable_profile(tomllib.load(file))


def editable_profile(profile):
    curves = profile_curves(profile)
    settings = []
    for label, curve in zip(("main", "second"), curves):
        transition = stop_transition(curve)
        try:
            editor = profile.get("editor", {}).get(label, {})
            anchors = [Anchor(*point) for point in editor["anchors"]]
            hysteresis = editor["hysteresis"]
            if fit_curve(anchors, hysteresis, curve[0].duty, stop_below=transition[0] if transition else None) == curve:
                settings.append(([anchor for anchor in anchors if anchor.duty > 0] if transition else anchors, hysteresis))
                continue
        except (AttributeError, KeyError, TypeError, ValueError):
            pass
        hysteresis = transition[1] - transition[0] if transition else curve[1].up - curve[0].down
        settings.append((suggested_anchors(curve), max(1, hysteresis)))
    return curves, settings


def save_profile(path: Path, main: list[Point], second: list[Point], *, settings=None) -> None:
    path.write_text(format_profile(main, second, settings=settings), encoding="utf-8")


def format_profile(main: list[Point], second: list[Point], *, settings=None) -> str:
    rows = []
    for key, points in (("main", main), ("second", second)):
        rows.extend((f"[{key}]", "levels = ["))
        for point in points:
            fields = [f"{name} = {value}" for name, value in vars(point).items() if value is not None]
            rows.append("  { " + ", ".join(fields) + " },")
        rows.extend(("]", ""))
    if settings is not None:
        for key, (anchors, hysteresis) in zip(("main", "second"), settings):
            values = ", ".join(f"[{point.temperature}, {point.duty}]" for point in anchors)
            rows.extend((f"[editor.{key}]", f"hysteresis = {hysteresis}", f"anchors = [{values}]", ""))
    return "\n".join(rows)
