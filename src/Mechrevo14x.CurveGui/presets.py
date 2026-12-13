from hashlib import sha256
import json
import tomllib

from curve_model import Anchor, editable_profile, fit_curve, format_profile, load_editable


PRESETS = (
    ("quiet", "静音散热", 7, ((46, 25), (58, 33), (69, 49), (78, 70), (85, 100))),
    ("standard", "标准散热", 6, ((40, 28), (53, 41), (65, 59), (73, 82), (78, 100))),
    ("aggressive", "积极散热", None, ()),
    ("super-aggressive", "超积极散热", None, ()),
)


def builtin_profile(key, root):
    if key in ("aggressive", "super-aggressive"):
        return load_editable(root / f"fan-table-{key}.toml")
    _, _, hysteresis, values = next(preset for preset in PRESETS if preset[0] == key)
    anchors = [Anchor(*point) for point in values]
    curve = fit_curve(anchors, hysteresis)
    return (curve, list(curve)), [(anchors, hysteresis), (list(anchors), hysteresis)]


class PresetLibrary:
    def __init__(self, settings):
        self.settings = settings
        self.items = {}
        if settings is not None:
            settings.beginGroup("customPresets")
            try:
                for key in settings.childKeys():
                    try:
                        item = json.loads(settings.value(key, "{}"))
                        name, profile = item["name"], item["profile"]
                        if isinstance(name, str) and isinstance(profile, str):
                            self.items[name] = profile
                    except (KeyError, TypeError, ValueError):
                        continue
            finally:
                settings.endGroup()

    def save(self, name, curves, editor):
        profile = format_profile(*curves, settings=editor)
        if self.settings is not None:
            self.settings.setValue(self.setting_key(name), json.dumps({"name": name, "profile": profile}, ensure_ascii=False))
            self.settings.sync()
            if self.settings.status() != self.settings.Status.NoError:
                raise OSError("无法保存自定义预设。")
        self.items[name] = profile

    def delete(self, name):
        if name not in self.items:
            return
        if self.settings is not None:
            self.settings.remove(self.setting_key(name))
            self.settings.sync()
            if self.settings.status() != self.settings.Status.NoError:
                raise OSError("无法删除自定义预设。")
        del self.items[name]

    @staticmethod
    def setting_key(name):
        return f"customPresets/{sha256(name.encode('utf-8')).hexdigest()}"

    def load(self, name):
        return editable_profile(tomllib.loads(self.items[name]))
