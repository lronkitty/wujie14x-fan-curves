import argparse
from dataclasses import asdict
import json
from pathlib import Path
import sys
import tomllib

from PyQt6.QtCore import QEvent, QLibraryInfo, QPointF, QProcess, QRectF, QSettings, Qt, QTimer, QTranslator, pyqtSignal
from PyQt6.QtGui import QColor, QIcon, QPainter, QPainterPath, QPen
from PyQt6.QtWidgets import (QApplication, QDialog, QPlainTextEdit, QButtonGroup, QComboBox, QFileDialog, QFrame, QHBoxLayout, QLabel,
                             QInputDialog, QMainWindow, QMenu, QMessageBox, QPushButton, QSpinBox, QSystemTrayIcon,
                             QVBoxLayout, QWidget)

from curve_model import Anchor, editable_profile, fit_curve, format_profile, load_editable, save_profile, stop_transition, validate
from execution_log import ExecutionLog, default_log_path
from language import system_language, translate
from presets import PRESETS, PresetLibrary, builtin_profile
from startup import (ELEVATION_REQUESTED, Startup, is_admin, protected_curve_path, protected_state_path,
                     request_manual_elevation)


ROOT = Path(__file__).resolve().parents[2] if not getattr(sys, "frozen", False) else Path(sys._MEIPASS)
DEFAULT = ROOT / "fan-table-super-aggressive.toml"
ICON = (ROOT if getattr(sys, "frozen", False) else Path(__file__).parent) / "wujie-fan.ico"
UI = """
QWidget { background: #f1f4f8; color: #182638; font: 13px 'Microsoft YaHei UI'; }
QFrame[panel='true'] { background: #ffffff; border: 1px solid #d9e2ed; border-radius: 10px; }
QFrame[panel='true'] QLabel, QFrame[panel='true'] QSpinBox { background: transparent; }
QLabel#title { font-size: 26px; font-weight: 700; }
QLabel[muted='true'] { color: #526579; }
QLabel[metric='true'] { color: #183b58; font-size: 19px; font-weight: 700; }
QLabel[heading='true'] { font-size: 16px; font-weight: 700; }
QPushButton { background: #fff; border: 1px solid #ccd8e5; padding: 7px 12px; border-radius: 6px; }
QPushButton:hover { background: #e7eff7; }
QPushButton#apply { background: #126d71; border-color: #126d71; color: #fff; font-weight: 700; }
QPushButton#apply:hover { background: #0d585d; }
QPushButton:disabled, QPushButton#apply:disabled { color: #6e8297; background: #e8edf2; border-color: #d9e2eb; }
QPushButton:checked { background: #dceff0; border-color: #83b6b7; color: #12575c; font-weight: 700; }
QSpinBox, QComboBox { border: 1px solid #ccd8e5; border-radius: 5px; padding: 4px 7px; selection-background-color: #b9e2e4; }
QSpinBox:focus { background: #e5f5f5; }
"""


class Plot(QWidget):
    changed = pyqtSignal()
    hint = pyqtSignal(str)

    def __init__(self, profile):
        super().__init__()
        self.setMinimumHeight(280)
        self.setMouseTracking(True)
        self.selected = 0
        self.dragging = None
        self.load(profile)

    def load(self, profile):
        curves, settings = profile
        self.curves = [list(curve) for curve in curves]
        self.anchors = [anchors for anchors, _ in settings]
        self.hysteresis = [hysteresis for _, hysteresis in settings]
        self.stops = [transition[0] if (transition := stop_transition(curve)) else None for curve in self.curves]
        high = max(anchor.temperature for anchors in self.anchors for anchor in anchors)
        self.maximum = min(254, max(100, ((high + 9) // 10) * 10))
        self.update()

    def change_hysteresis(self, value):
        if self.hysteresis[self.selected] != value:
            self.fit(hysteresis=value)

    def change_stop(self, value):
        if self.stops[self.selected] != value:
            self.fit(stop_below=value)

    def fit(self, *, anchors=None, hysteresis=None, stop_below=None):
        i = self.selected
        anchors = self.anchors[i] if anchors is None else anchors
        hysteresis = self.hysteresis[i] if hysteresis is None else hysteresis
        stop_below = self.stops[i] if stop_below is None else stop_below
        try:
            curve = fit_curve(anchors, hysteresis, self.curves[i][0].duty, stop_below=stop_below)
        except ValueError as error:
            self.hint.emit(str(error))
            self.changed.emit()
            return False
        self.curves[i] = curve
        self.anchors[i] = anchors
        self.hysteresis[i] = hysteresis
        transition = stop_transition(curve)
        self.stops[i] = transition[0] if transition else None
        self.changed.emit()
        self.update()
        return True

    def chart(self):
        return QRectF(62, 23, self.width() - 91, self.height() - 77)

    def coordinates(self, temperature, duty):
        chart = self.chart()
        return QPointF(chart.left() + temperature / self.maximum * chart.width(),
                       chart.bottom() - duty / 100 * chart.height())

    def paintEvent(self, _event):
        painter = QPainter(self)
        painter.setRenderHint(QPainter.RenderHint.Antialiasing)
        painter.fillRect(self.rect(), QColor("#ffffff"))
        chart = self.chart()
        transition = stop_transition(self.curves[self.selected])
        if transition:
            stop, start, duty = transition
            painter.fillRect(QRectF(self.coordinates(stop, duty), self.coordinates(start, 0)), QColor("#def0ed"))
        for duty in (0, 25, 50, 75, 100):
            left, right = self.coordinates(0, duty), self.coordinates(self.maximum, duty)
            painter.setPen(QColor("#e1e9f2"))
            painter.drawLine(left, right)
            painter.setPen(QColor("#4d647c"))
            painter.drawText(QPointF(12, left.y() + 4), f"{duty}%")
        step = 10 if self.maximum <= 100 else 25
        for temperature in range(0, self.maximum + 1, step):
            x = self.coordinates(temperature, 0).x()
            painter.setPen(QColor("#edf1f6"))
            painter.drawLine(QPointF(x, chart.top()), QPointF(x, chart.bottom()))
            painter.setPen(QColor("#4d647c"))
            painter.drawText(QPointF(x - 10, chart.bottom() + 22), f"{temperature}°")

        i = self.selected
        accent = QColor("#12777a" if i == 0 else "#476fba")
        painter.setClipRect(chart.adjusted(-1, -1, 1, 1))
        if self.curves[0] != self.curves[1]:
            self.draw_steps(painter, self.curves[1 - i], True, QPen(QColor("#b7c9d9"), 1.5))
        self.draw_steps(painter, self.curves[i], False, QPen(accent, 1.8, Qt.PenStyle.DashLine))
        self.draw_steps(painter, self.curves[i], True, QPen(accent, 2.7))
        painter.setClipping(False)
        if transition:
            marker = self.coordinates(transition[0], 0)
            painter.setPen(QPen(accent, 1.8))
            painter.setBrush(QColor("#def0ed"))
            square = QRectF(marker.x() - 4, marker.y() - 4, 8, 8)
            painter.drawRect(square)
        for index, anchor in enumerate(self.anchors[i]):
            painter.setPen(QPen(accent, 2.5))
            painter.setBrush(accent if index == self.dragging else QColor("#ffffff"))
            position = self.coordinates(anchor.temperature, anchor.duty)
            painter.drawEllipse(position, 6, 6)

    def draw_steps(self, painter, curve, warming, pen):
        painter.setPen(pen)
        path = QPainterPath(self.coordinates(0, curve[0].duty))
        for index in range(1, len(curve)):
            threshold = curve[index].up if warming else curve[index - 1].down
            path.lineTo(self.coordinates(threshold, curve[index - 1].duty))
            path.lineTo(self.coordinates(threshold, curve[index].duty))
        path.lineTo(self.coordinates(self.maximum, curve[-1].duty))
        painter.drawPath(path)

    def values_at(self, position):
        chart = self.chart()
        temperature = round((position.x() - chart.left()) * self.maximum / chart.width())
        duty = round((chart.bottom() - position.y()) * 100 / chart.height())
        return max(1, min(self.maximum, temperature)), max(0, min(100, duty))

    def index_at(self, position):
        nearest = None
        radius_squared = 100
        for index, anchor in enumerate(self.anchors[self.selected]):
            offset = position - self.coordinates(anchor.temperature, anchor.duty)
            distance = offset.x() ** 2 + offset.y() ** 2
            if distance <= radius_squared:
                nearest = index
                radius_squared = distance
        return nearest

    def mousePressEvent(self, event):
        if not self.chart().adjusted(-8, -8, 8, 8).contains(event.position()):
            return
        anchors = self.anchors[self.selected]
        index = self.index_at(event.position())
        if event.button() == Qt.MouseButton.RightButton and index is not None:
            if len(anchors) > 1:
                self.fit(anchors=anchors[:index] + anchors[index + 1:])
            else:
                self.hint.emit("每条曲线至少保留一个控制点。")
        elif event.button() == Qt.MouseButton.LeftButton:
            if index is None:
                temperature, duty = self.values_at(event.position())
                stop = self.stops[self.selected]
                if stop is not None and (temperature <= stop or duty == 0):
                    self.hint.emit("在“停转低于”里调整 0% 停转点。")
                    return
                index = next((i for i, point in enumerate(anchors) if point.temperature >= temperature), len(anchors))
                if index == len(anchors) or temperature != anchors[index].temperature:
                    if len(anchors) == 15:
                        self.hint.emit("已达到 15 个控制点。请移动或删除已有的点。")
                        return
                    duty = self.clamp_duty(anchors, index, index, duty)
                    if duty is None:
                        self.hint.emit("相邻控制点之间没有更高的整数占空比，请先移动其中一个点。")
                        return
                    if not self.fit(anchors=anchors[:index] + [Anchor(temperature, duty)] + anchors[index:]):
                        return
            self.dragging = index
            self.update()

    def clamp_duty(self, anchors, index, next_index, duty):
        minimum = anchors[index - 1].duty + 1 if index else max(1, self.curves[self.selected][0].duty)
        maximum = anchors[next_index].duty - 1 if next_index < len(anchors) else 100
        if minimum > maximum:
            return None
        return max(minimum, min(maximum, duty))

    def mouseMoveEvent(self, event):
        temperature, duty = self.values_at(event.position())
        if self.dragging is None:
            self.setCursor(Qt.CursorShape.OpenHandCursor if self.index_at(event.position()) is not None
                           else Qt.CursorShape.CrossCursor)
            return
        anchors = self.anchors[self.selected]
        index = self.dragging
        low = anchors[index - 1].temperature + 1 if index else 1
        if index == 0 and self.stops[self.selected] is not None:
            low = self.stops[self.selected] + 1
        high = anchors[index + 1].temperature - 1 if index + 1 < len(anchors) else self.maximum
        moved = Anchor(max(low, min(high, temperature)), self.clamp_duty(anchors, index, index + 1, duty))
        if moved != anchors[index]:
            if not self.fit(anchors=anchors[:index] + [moved] + anchors[index + 1:]):
                return
        self.hint.emit(f"{moved.temperature} °C · {moved.duty}%")

    def mouseReleaseEvent(self, _event):
        self.dragging = None
        self.update()


class Window(QMainWindow):
    def __init__(self, simulate=False, settings=None, log_path=None):
        super().__init__()
        self.simulate = simulate
        self.quit_on_close = False
        self.settings = settings if settings is not None else (None if simulate else QSettings("Mechrevo14x", "CurveGui"))
        self.startup = Startup(simulate)
        self.library = PresetLibrary(self.settings)
        self.protected_state = None if simulate else protected_state_path()
        self.protected_curve = protected_curve_path(self.protected_state) if self.protected_state is not None else None
        if log_path is None and not simulate:
            log_path = self.protected_state / "execution.log" if self.protected_state is not None else default_log_path()
        self.execution_log = ExecutionLog(log_path)
        self.login_resume = False
        self.scheduled_login = False
        self.automatic_apply = False
        self.last_monitor_error = None
        self.start_in_tray = self.preference("startInTray", False)
        self.minimize_to_tray = self.preference("minimizeToTray", True)
        saved_language = self.settings.value("language") if self.settings is not None else None
        self.language = saved_language if saved_language in ("en", "zh") else system_language()
        self.labels = []
        self.qt_translator = QTranslator(self)
        self.status_source = ""
        self.status_values = {}
        self.status_preceding = None
        self.hint_source = "点击加点　拖动调整　右键删除"
        self.pending_close = False
        self.initial_read_pending = True
        self.operation = None
        self.next_action = None
        self.busy = False
        self.session_payload = None
        self.active_payload = None
        self.boost_active = False
        self.session_stopping = False
        self.session_restored = False
        self.outcome = None
        self.baseline = None
        self.fan_linked = None
        self.firmware = None
        self.firmware_can_control = simulate
        self.firmware_can_boost = simulate
        self.background_monitoring = False
        self.latest_sample = None
        self.buffer = b""
        self.payload = b""
        self.process = QProcess(self)
        self.process.started.connect(self.write_payload)
        self.process.readyReadStandardOutput.connect(self.read_output)
        self.process.errorOccurred.connect(self.process_error)
        self.process.finished.connect(self.finished)
        self.simulated_timer = QTimer(self)
        self.simulated_timer.setInterval(1000)
        self.simulated_timer.timeout.connect(self.simulated_sample)
        self.background_timer = QTimer(self)
        self.background_timer.setInterval(10000)
        self.background_timer.timeout.connect(self.display_latest_sample)
        self.simulated_tick = 0
        self.resize(930, 640)
        self.setMinimumSize(720, 510)

        content = QWidget()
        self.setCentralWidget(content)
        layout = QVBoxLayout(content)
        layout.setContentsMargins(20, 15, 20, 14)
        layout.setSpacing(9)
        title_row = QHBoxLayout()
        heading = QLabel()
        self.bind(heading.setText, "无界 14X 风扇曲线")
        heading.setObjectName("title")
        title_row.addWidget(heading)
        title_row.addStretch()
        self.settings_button = QPushButton()
        self.bind(self.settings_button.setText, "设置")
        self.settings_menu = QMenu(self.settings_button)
        self.settings_button.setMenu(self.settings_menu)
        self.startup_action = self.settings_menu.addAction("")
        self.resume_action = self.settings_menu.addAction("")
        self.start_tray_action = self.settings_menu.addAction("")
        self.minimize_action = self.settings_menu.addAction("")
        for action, label in ((self.startup_action, "登录 Windows 时启动"),
                              (self.resume_action, "登录时恢复并应用上次的曲线"),
                              (self.start_tray_action, "自启时隐藏到通知区域"),
                              (self.minimize_action, "最小化到通知区域")):
            action.setCheckable(True)
            self.bind(action.setText, label)
        self.startup_action.triggered.connect(self.toggle_startup)
        self.resume_action.triggered.connect(self.toggle_resume)
        self.start_tray_action.triggered.connect(self.toggle_start_tray)
        self.minimize_action.triggered.connect(self.toggle_minimize)
        self.settings_menu.aboutToShow.connect(self.refresh_startup)
        log_action = self.settings_menu.addAction("")
        self.bind(log_action.setText, "打开执行日志")
        log_action.triggered.connect(self.open_execution_log)
        title_row.addWidget(self.settings_button)
        self.languages = QComboBox()
        self.languages.addItem("English", "en")
        self.languages.addItem("简体中文", "zh")
        self.languages.setCurrentIndex(self.languages.findData(self.language))
        title_row.addWidget(self.languages)
        layout.addLayout(title_row)
        self.support = QLabel()
        self.support.setProperty("muted", True)
        layout.addWidget(self.support)

        metrics = QHBoxLayout()
        self.metrics = {}
        for key, label in (("temperature", "EC 温度"), ("main", "主风扇"), ("second", "第二风扇"), ("power", "SPL / sPPT / fPPT")):
            frame = QFrame()
            frame.setProperty("panel", True)
            box = QVBoxLayout(frame)
            box.setContentsMargins(11, 6, 11, 6)
            caption = QLabel()
            self.bind(caption.setText, label)
            caption.setProperty("muted", True)
            value = QLabel("—")
            value.setProperty("metric", True)
            box.addWidget(caption)
            box.addWidget(value)
            metrics.addWidget(frame, 2 if key == "power" else 1)
            self.metrics[key] = value
        layout.addLayout(metrics)

        chart = QFrame()
        chart.setProperty("panel", True)
        chart_layout = QVBoxLayout(chart)
        chart_layout.setContentsMargins(12, 10, 12, 9)
        controls = QHBoxLayout()
        self.fans = QButtonGroup(self)
        for i, label in enumerate(("主风扇", "第二风扇")):
            button = QPushButton()
            self.bind(button.setText, label)
            self.bind(button.setToolTip, "标签只选择编辑哪张表。应用会下发两张表并保留原厂联动设置。")
            button.setCheckable(True)
            button.setChecked(i == 0)
            self.fans.addButton(button, i)
            controls.addWidget(button)
        self.fans.idClicked.connect(self.choose_fan)
        hysteresis_label = QLabel()
        self.bind(hysteresis_label.setText, "拟合回滞")
        controls.addWidget(hysteresis_label)
        self.hysteresis = QSpinBox()
        self.hysteresis.setRange(1, 254)
        self.hysteresis.setSuffix(" °C")
        self.bind(self.hysteresis.setToolTip, "重新拟合时，控制降档阈值比升档阈值低多少度。")
        controls.addWidget(self.hysteresis)
        controls.addStretch()
        self.legend = QLabel()
        self.legend.setProperty("muted", True)
        controls.addWidget(self.legend)
        chart_layout.addLayout(controls)
        self.has_current = False
        profile = load_editable(DEFAULT)
        if self.settings is not None and self.settings.contains("current"):
            try:
                profile = editable_profile(tomllib.loads(self.settings.value("current")))
                self.has_current = True
            except (AttributeError, KeyError, TypeError, ValueError, IndexError) as error:
                self.execution_log.event("current-load-error", error)
        self.plot = Plot(profile)
        self.plot.changed.connect(self.edited)
        self.plot.changed.connect(self.save_current)
        self.hysteresis.setValue(self.plot.hysteresis[0])
        self.hysteresis.valueChanged.connect(self.plot.change_hysteresis)
        chart_layout.addWidget(self.plot, 1)
        self.stop_row = QWidget()
        self.stop_row.setStyleSheet("background: transparent;")
        stop_layout = QHBoxLayout(self.stop_row)
        stop_layout.setContentsMargins(2, 0, 2, 0)
        stop_label = QLabel()
        self.bind(stop_label.setText, "停转低于")
        stop_layout.addWidget(stop_label)
        self.stop_spin = QSpinBox()
        self.stop_spin.setSuffix(" °C")
        self.stop_spin.setKeyboardTracking(False)
        self.stop_spin.valueChanged.connect(self.plot.change_stop)
        stop_layout.addWidget(self.stop_spin)
        self.start_summary = QLabel()
        self.start_summary.setProperty("muted", True)
        stop_layout.addWidget(self.start_summary)
        stop_layout.addStretch()
        chart_layout.addWidget(self.stop_row)
        self.chart_hint = QLabel()
        self.chart_hint.setProperty("muted", True)
        self.plot.hint.connect(self.set_hint)
        chart_layout.addWidget(self.chart_hint)
        layout.addWidget(chart, 1)

        actions = QHBoxLayout()
        self.open_button = self.button(actions, "打开", self.open_curve)
        self.save_button = self.button(actions, "保存", self.save_curve)
        self.presets = QPushButton()
        self.bind(self.presets.setText, "预设")
        self.preset_menu = QMenu(self.presets)
        self.presets.setMenu(self.preset_menu)
        actions.addWidget(self.presets)
        actions.addStretch()
        self.boost_button = self.button(actions, "开启强冷", self.toggle_boost)
        self.bind(self.boost_button.setToolTip, "强冷与自定义曲线不能同时应用。强冷期间检查原有功耗限制。")
        self.restore_button = self.button(actions, "恢复原厂", self.restore)
        self.apply_button = self.button(actions, "应用曲线", self.apply)
        self.apply_button.setObjectName("apply")
        layout.addLayout(actions)
        self.status = QLabel()
        self.status.setWordWrap(True)
        self.status.setMinimumHeight(22)
        self.status.setProperty("muted", True)
        layout.addWidget(self.status)
        self.setup_tray()
        self.refresh_startup()
        self.languages.currentIndexChanged.connect(lambda: self.set_language(self.languages.currentData()))
        self.set_status("等待应用。当前保持原厂自动控制。" if simulate else "就绪。应用前会读取当前功耗限制。")
        self.set_language(self.language)
        self.set_busy(False)

    def preference(self, key, default):
        return self.settings.value(key, default, type=bool) if self.settings is not None else default

    def set_preference(self, key, value):
        if self.settings is not None:
            self.settings.setValue(key, value)

    def refresh_startup(self):
        try:
            registered = self.startup.enabled()
            resume = self.startup.login_task("status") if self.protected_state is not None else self.preference("resumeAtLogin", False)
        except OSError as error:
            self.execution_log.event("startup-status-error", error)
            registered = False
            resume = False
        self.startup_action.setChecked(registered or resume)
        self.resume_action.setChecked(resume)
        self.start_tray_action.setChecked(self.start_in_tray)
        self.start_tray_action.setEnabled(registered or resume)
        self.minimize_action.setChecked(self.minimize_to_tray)

    def toggle_startup(self, enabled):
        try:
            if not enabled and self.protected_state is not None and self.startup.login_task("status"):
                self.startup.login_task("disable")
            self.startup.set_enabled(enabled, resume=self.preference("resumeAtLogin", False))
            if not enabled:
                self.set_preference("resumeAtLogin", False)
            self.set_status("登录自启已开启。" if enabled else "登录自启已关闭。")
        except OSError as error:
            self.execution_log.event("startup-configuration-error", error)
            self.set_status("无法更新 Windows 登录自启设置。")
        self.refresh_startup()

    def toggle_resume(self, enabled):
        try:
            if self.protected_state is not None:
                self.startup.login_task("enable" if enabled else "disable")
                if not enabled:
                    self.startup.set_enabled(True)
                self.set_preference("resumeAtLogin", False)
            else:
                self.startup.set_enabled(True, resume=enabled)
                self.set_preference("resumeAtLogin", enabled)
            self.execution_log.event("resume-at-login", "enabled" if enabled else "disabled")
            source = "管理员登录任务已开启。" if self.protected_state is not None else "登录时同意管理员授权后将自动恢复和应用。"
            self.set_status(source if enabled else "登录时将仅监测。")
        except OSError as error:
            self.execution_log.event("startup-configuration-error", error)
            self.set_status("无法更新 Windows 登录自启设置。")
        self.refresh_startup()

    def open_execution_log(self):
        path = self.execution_log.path
        if path is None or self.execution_log.logger is None:
            self.set_status("无法打开执行日志。")
            return
        if not hasattr(self, "log_dialog"):
            dialog = self.log_dialog = QDialog(self)
            dialog.resize(900, 480)
            layout = QVBoxLayout(dialog)
            layout.addWidget(QLabel(str(path)))
            view = self.log_view = QPlainTextEdit()
            view.setReadOnly(True)
            view.setLineWrapMode(QPlainTextEdit.LineWrapMode.NoWrap)
            layout.addWidget(view)
            timer = QTimer(dialog)
            timer.setInterval(1000)
            timer.timeout.connect(self.refresh_log)
            dialog.finished.connect(lambda _: timer.stop())
            self.log_timer = timer
        self.log_dialog.setWindowTitle(self.text("打开执行日志"))
        self.refresh_log()
        self.log_timer.start()
        self.log_dialog.show()
        self.log_dialog.raise_()

    def refresh_log(self):
        try:
            text = self.execution_log.path.read_text(encoding="utf-8", errors="replace")
        except OSError:
            text = self.text("无法打开执行日志。")
        view = self.log_view
        if text.rstrip() == view.toPlainText():
            return
        bar = view.verticalScrollBar()
        position = bar.value() if bar.value() < bar.maximum() else None
        view.setPlainText(text.rstrip())
        bar.setValue(bar.maximum() if position is None else position)

    def toggle_start_tray(self, enabled):
        self.start_in_tray = enabled
        self.set_preference("startInTray", enabled)

    def toggle_minimize(self, enabled):
        self.minimize_to_tray = enabled
        self.set_preference("minimizeToTray", enabled)

    def setup_tray(self):
        self.setWindowIcon(QIcon(str(ICON)))
        self.tray = QSystemTrayIcon(self.windowIcon(), self)
        self.tray_menu = QMenu(self)
        for label, callback in (("显示窗口", self.show_main), ("恢复原厂", self.restore), ("恢复并退出", self.close)):
            action = self.tray_menu.addAction("")
            self.bind(action.setText, label)
            action.triggered.connect(callback)
        self.tray.setContextMenu(self.tray_menu)
        self.refresh_tray_tooltip()
        self.tray.activated.connect(self.tray_activated)

    def refresh_tray_tooltip(self):
        self.tray.setToolTip("\n".join(
            f"{self.text(label)} · {self.metrics[key].text()}"
            for key, label in (("temperature", "EC 温度"), ("main", "主风扇"), ("second", "第二风扇"))
        ))

    def present(self, autostart=False, resume_curve=False, scheduled=False):
        self.scheduled_login = scheduled and (self.simulate or self.protected_state is not None)
        self.login_resume = autostart and (self.scheduled_login or (resume_curve and self.preference("resumeAtLogin", False)))
        self.execution_log.event("launch", f"autostart={autostart} reapply={self.login_resume}")
        if QSystemTrayIcon.isSystemTrayAvailable() and not self.tray.icon().isNull():
            self.tray.show()
        if autostart and self.start_in_tray and self.tray.isVisible():
            self.initial_read_pending = False
            self.update_monitor_cadence()
            QTimer.singleShot(0, self.start_initial_operation)
        else:
            self.show()

    def show_main(self):
        self.showNormal()
        self.raise_()
        self.activateWindow()

    def tray_activated(self, reason):
        if reason in (QSystemTrayIcon.ActivationReason.Trigger, QSystemTrayIcon.ActivationReason.DoubleClick):
            self.show_main()

    def changeEvent(self, event):
        super().changeEvent(event)
        if event.type() == QEvent.Type.WindowStateChange and getattr(self, "tray", None):
            self.update_monitor_cadence()
            if self.isMinimized() and self.minimize_to_tray and self.tray.isVisible():
                QTimer.singleShot(0, self.hide_if_minimized)

    def hide_if_minimized(self):
        if self.isMinimized() and self.minimize_to_tray and self.tray.isVisible():
            self.hide()

    def showEvent(self, event):
        super().showEvent(event)
        self.update_monitor_cadence()
        if self.initial_read_pending:
            self.initial_read_pending = False
            QTimer.singleShot(0, self.start_initial_operation)

    def start_initial_operation(self):
        if self.login_resume:
            if self.simulate or is_admin():
                self.start_process("recover")
                return
            self.login_resume = False
            self.execution_log.event("auto-restore-aborted", "administrator access unavailable")
            self.set_status("自启恢复需要管理员权限。请查看执行日志。")
        self.start_monitor()

    def hideEvent(self, event):
        super().hideEvent(event)
        self.update_monitor_cadence()

    def update_monitor_cadence(self):
        background = self.isMinimized() or not self.isVisible()
        if self.background_monitoring == background:
            return
        self.background_monitoring = background
        if background and (self.active_payload is not None or self.boost_active):
            self.background_timer.start()
        elif not background:
            self.background_timer.stop()
            self.display_latest_sample()
        if self.operation != "monitor" or self.next_action is not None or self.pending_close:
            return
        if self.simulate:
            self.simulated_timer.setInterval(10000 if background else 1000)
            if not background:
                self.simulated_sample()
        elif self.process.state() == QProcess.ProcessState.Running:
            self.process.write(b"slow\n" if background else b"fast\n")

    def start_monitor(self):
        if (self.isVisible() or self.tray.isVisible()) and self.operation is None and not self.pending_close:
            self.start_process("monitor")

    def bind(self, setter, source):
        self.labels.append((setter, source))
        setter(self.text(source))

    def text(self, source, **values):
        return translate(source, self.language, **values)

    def set_language(self, language):
        self.language = language
        if self.settings is not None and self.settings.value("language") != language:
            self.settings.setValue("language", language)
            self.settings.sync()
        app = QApplication.instance()
        app.removeTranslator(self.qt_translator)
        if language == "zh" and self.qt_translator.load("qtbase_zh_CN", QLibraryInfo.path(QLibraryInfo.LibraryPath.TranslationsPath)):
            app.installTranslator(self.qt_translator)
        self.setWindowTitle(self.text("无界 14X 风扇曲线") + (self.text(" · 模拟") if self.simulate else ""))
        for setter, source in self.labels:
            setter(self.text(source))
        self.set_hint(self.hint_source)
        self.set_status(self.status_source, preceding=self.status_preceding, **self.status_values)
        self.refresh_support()
        self.refresh_tray_tooltip()
        self.edited()
        self.update_boost()
        self.rebuild_presets()

    def rebuild_presets(self):
        self.preset_menu.clear()
        for key, label, _, _ in PRESETS:
            action = self.preset_menu.addAction(self.text(label))
            action.triggered.connect(lambda _checked=False, key=key, label=label: self.load_preset(key, label))
        names = sorted(self.library.items, key=str.casefold)
        if names:
            self.preset_menu.addSeparator()
            self.preset_menu.addSection(self.text("自定义预设"))
            for name in names:
                action = self.preset_menu.addAction(name.replace("&", "&&"))
                action.triggered.connect(lambda _checked=False, name=name: self.load_preset(name))
        self.preset_menu.addSeparator()
        self.preset_menu.addAction(self.text("另存为预设…"), self.save_preset)
        if names:
            delete_menu = self.preset_menu.addMenu(self.text("删除自定义预设"))
            for name in names:
                action = delete_menu.addAction(name.replace("&", "&&"))
                action.triggered.connect(lambda _checked=False, name=name: self.delete_preset(name))

    def load_preset(self, key, label=None):
        try:
            profile = builtin_profile(key, ROOT) if label is not None else self.library.load(key)
            self.plot.load(profile)
            self.choose_fan(self.plot.selected)
            self.save_current()
            self.set_status("已载入 {name}。", name=self.text(label) if label else key)
        except (OSError, ValueError, KeyError) as error:
            self.set_status(str(error))

    def save_preset(self):
        name, accepted = QInputDialog.getText(self, self.text("另存为预设…"), self.text("预设名称"))
        if not accepted or not name.strip():
            return
        name = name.strip()
        if name in self.library.items and QMessageBox.question(
                self, self.text("另存为预设…"), self.text("覆盖预设 {name}？", name=name)) != QMessageBox.StandardButton.Yes:
            return
        try:
            self.library.save(name, self.current_curves(), zip(self.plot.anchors, self.plot.hysteresis))
            self.rebuild_presets()
            self.set_status("已保存 {name}。", name=name)
        except (OSError, ValueError) as error:
            self.set_status(str(error))

    def delete_preset(self, name):
        if QMessageBox.question(self, self.text("删除自定义预设"), self.text("删除预设 {name}？", name=name),
                                QMessageBox.StandardButton.Yes | QMessageBox.StandardButton.No,
                                QMessageBox.StandardButton.No) != QMessageBox.StandardButton.Yes:
            return
        try:
            self.library.delete(name)
        except OSError as error:
            self.set_status(str(error))
            return
        self.rebuild_presets()
        self.set_status("已删除预设 {name}。", name=name)

    def refresh_support(self):
        if self.firmware:
            text = f"WUJIE14XA · BIOS {self.firmware['bios']} · EC {self.firmware['ec']}"
            if not self.firmware_can_control:
                text += " · " + self.text("只读监测")
        else:
            text = self.text("模拟模式 · 无硬件操作" if self.simulate else "WUJIE14XA · 正在识别固件")
        if self.fan_linked is not None:
            text += " · " + self.text("风扇联动" if self.fan_linked else "EC 独立控制标志已置位")
        self.support.setText(text)

    def set_status(self, source, *, preceding=None, **values):
        self.status_source, self.status_preceding, self.status_values = source, preceding, values
        text = self.text(source, **values)
        if preceding:
            text = f"{self.text(preceding)} {text}"
        self.status.setText(text)

    def set_hint(self, source):
        self.hint_source = source
        self.chart_hint.setText(self.text(source))

    def button(self, layout, text, callback):
        button = QPushButton()
        self.bind(button.setText, text)
        button.clicked.connect(callback)
        layout.addWidget(button)
        return button

    def edited(self):
        selected = self.plot.selected
        count = len(self.plot.anchors[selected])
        self.legend.setText(self.text("{count} 个控制点 → 16 档　实线升温 · 虚线降温", count=count))
        self.hysteresis.blockSignals(True)
        self.hysteresis.setValue(self.plot.hysteresis[selected])
        self.hysteresis.blockSignals(False)
        curve = self.plot.curves[selected]
        transition = stop_transition(curve)
        self.stop_row.setVisible(transition is not None)
        if transition:
            stop, start, duty = transition
            self.stop_spin.blockSignals(True)
            self.stop_spin.setRange(next(i - 1 for i, point in enumerate(curve) if point.duty > 0), start - 1)
            self.stop_spin.setValue(stop)
            self.stop_spin.blockSignals(False)
            self.start_summary.setText(self.text("超过 {start} °C 时以 {duty}% 起转。阴影内保持原状态。", start=start, duty=duty))
        self.update_apply()
        self.plot.update()

    def choose_fan(self, index):
        self.plot.selected = index
        self.set_hint("点击加点　拖动调整　右键删除")
        self.edited()

    def save_current(self):
        if self.settings is None:
            return
        # QSettings batches disk writes during drag. Drafts never authorize a hardware apply.
        draft = format_profile(*self.plot.curves, settings=zip(self.plot.anchors, self.plot.hysteresis))
        self.settings.setValue("current", draft)
        self.has_current = True

    def current_curves(self):
        curves = self.plot.curves
        for label, points in zip(("主风扇", "第二风扇"), curves):
            validate(points, label)
        return curves

    def load_curve(self, path):
        try:
            self.plot.load(load_editable(path))
            self.choose_fan(self.plot.selected)
            self.save_current()
            self.set_status("已载入 {name}。", name=path.name)
        except (OSError, ValueError) as error:
            self.set_status(str(error))

    def open_curve(self):
        path, _ = QFileDialog.getOpenFileName(self, self.text("打开曲线"), "", "TOML (*.toml)",
                                              options=QFileDialog.Option.DontUseNativeDialog)
        if path:
            self.load_curve(Path(path))

    def save_curve(self):
        try:
            curves = self.current_curves()
            path, _ = QFileDialog.getSaveFileName(self, self.text("保存曲线"), "fan-table.toml", "TOML (*.toml)",
                                                  options=QFileDialog.Option.DontUseNativeDialog)
            if path:
                save_profile(Path(path), *curves, settings=zip(self.plot.anchors, self.plot.hysteresis))
                self.set_status("已保存 {name}。", name=Path(path).name)
        except (OSError, ValueError) as error:
            self.set_status(str(error))

    def apply(self):
        # Interpret an in-progress spin box edit before validating the curve.
        if (widget := QApplication.focusWidget()) is not None:
            widget.clearFocus()
        try:
            self.current_curves()
        except ValueError as error:
            self.set_status(str(error))
            return
        payload = self.curve_payload()
        if self.busy or not self.firmware_can_control or self.operation == "boost" or payload == self.active_payload:
            return
        if self.operation == "session":
            self.session_payload = payload
            self.automatic_apply = False
            self.set_busy(True)
            self.set_status("正在更新曲线，保留首次保存的原厂表…")
            if self.simulate:
                QTimer.singleShot(50, lambda: self.simulated_start(reapply=True))
            else:
                update = (json.dumps(payload) + "\n").encode("utf-8")
                if self.process.write(update) != len(update):
                    self.stop_session()
                    self.set_status("无法发送曲线更新，正在恢复。")
        else:
            self.start("session", payload)

    def curve_payload(self):
        return {name: [asdict(point) for point in curve] for name, curve in zip(("main", "second"), self.plot.curves)}

    def update_apply(self):
        pending = self.active_payload is not None and self.curve_payload() != self.active_payload
        self.apply_button.setText(self.text("应用草稿" if pending else "应用曲线"))
        self.apply_button.setEnabled(self.firmware_can_control and not self.busy and self.operation != "boost" and
                                     (self.active_payload is None or pending))

    def update_boost(self):
        self.boost_button.setText(self.text("关闭强冷" if self.boost_active else "开启强冷"))
        timed_boost = self.firmware and self.firmware["ec"] == "2.12" and self.firmware_can_boost
        self.boost_button.setToolTip(self.text("EC 2.12 强冷约 7 秒后自动关闭。") if timed_boost else "")
        self.boost_button.setEnabled(self.firmware_can_boost and not self.busy and self.operation != "session")

    def toggle_boost(self):
        if self.operation == "boost":
            self.stop_session()
        elif self.firmware_can_boost and not self.busy:
            self.start("boost")

    def start(self, operation, payload=None):
        if self.operation == "monitor" and self.next_action is None:
            self.next_action = (operation, payload)
            self.set_busy(True)
            self.stop_monitor()
            return
        if self.operation is not None:
            return
        self.start_process(operation, payload)

    def stop_monitor(self):
        if self.simulate:
            self.simulated_timer.stop()
            self.finish_operation(True)
        else:
            self.process.closeWriteChannel()

    def start_process(self, operation, payload=None, *, automatic=False):
        self.operation = operation
        self.automatic_apply = automatic
        self.session_payload = payload
        self.session_stopping = False
        self.session_restored = False
        self.outcome = None
        self.buffer = b""
        self.baseline = None
        self.last_monitor_error = None
        self.execution_log.event(f"{operation}-start", f"automatic={automatic or self.login_resume}")
        if operation != "monitor":
            self.set_busy(True)
            self.set_status("正在读取 EC 与实际功耗…" if operation != "recover" else "正在恢复原厂状态…")
        if self.simulate:
            if operation == "monitor":
                self.simulated_timer.setInterval(10000 if self.background_monitoring else 1000)
                self.simulated_sample()
                self.simulated_timer.start()
            else:
                QTimer.singleShot(50, self.simulated_start)
            return
        app_folder = Path(sys.executable).parent if getattr(sys, "frozen", False) else ROOT / "artifacts" / "Mechrevo14x.CurveGui"
        folder = app_folder / "backend"
        self.payload = (json.dumps(payload) + "\n").encode("utf-8") if payload else b""
        self.process.setProgram(str(folder / "Mechrevo14x.CurveControl.exe"))
        arguments = [operation]
        if automatic:
            arguments.append("--preserve-power")
        elif operation == "recover" and self.login_resume and self.scheduled_login:
            arguments.append("--scheduled-login")
        self.process.setArguments(arguments)
        self.process.start()

    def write_payload(self):
        if self.payload:
            self.process.write(self.payload)
        elif self.operation == "monitor" and self.background_monitoring:
            self.process.write(b"slow\n")

    def set_busy(self, busy):
        self.busy = busy
        for widget in (self.plot, self.hysteresis, self.stop_spin, self.open_button, self.save_button, self.presets):
            widget.setEnabled(not busy)
        self.restore_button.setEnabled(self.firmware_can_control and
                                       (not busy or (self.operation in ("session", "boost") and not self.session_stopping)))
        self.update_apply()
        self.update_boost()

    def restore(self):
        if self.operation in ("session", "boost"):
            self.stop_session()
        elif self.firmware_can_control and self.operation in (None, "monitor"):
            self.start("recover")

    def stop_session(self):
        if self.session_stopping:
            return
        self.session_stopping = True
        self.set_busy(True)
        self.set_status("正在交还 EC 自动控制并核对功耗…")
        if self.simulate:
            self.simulated_timer.stop()
            QTimer.singleShot(50, self.simulated_restore)
        else:
            self.process.closeWriteChannel()

    def read_output(self):
        self.buffer += bytes(self.process.readAllStandardOutput())
        while b"\n" in self.buffer:
            line, self.buffer = self.buffer.split(b"\n", 1)
            try:
                self.receive(json.loads(line))
            except (ValueError, TypeError):
                self.execution_log.event("backend-output-error", self.operation)
                if self.operation in ("session", "boost"):
                    self.next_action = None
                    self.stop_session()
                self.set_status("后台输出无法读取，正在恢复。")

    def receive(self, report):
        kind = report.get("kind")
        message = report.get("message")
        if kind == "firmware":
            self.firmware = report["firmware"]
            self.firmware_can_control = self.firmware["canControl"]
            self.firmware_can_boost = self.firmware.get("canBoost", self.firmware_can_control)
            self.execution_log.event("firmware", self.firmware)
            self.refresh_support()
            self.set_busy(self.busy)
            if not self.firmware_can_control:
                self.set_status("当前固件仅支持只读监测，风扇控制和恢复未启用。")
            return
        if kind != "sample" and (kind != "partial" or message) and (kind != "monitor_error" or message != self.last_monitor_error):
            detail = message or ""
            telemetry = report.get("telemetry") or {}
            if limits := telemetry.get("power"):
                detail += f" SPL/sPPT/fPPT={limits['spl']}/{limits['slow']}/{limits['fast']} mW"
            if self.operation == "boost" and "mainRpm" in telemetry:
                detail += f" RPM={telemetry['mainRpm']}/{telemetry['secondRpm']}"
            self.execution_log.event(f"{self.operation}-{kind}", detail)
        if kind == "monitor_error":
            self.last_monitor_error = message
        elif kind in ("sample", "partial"):
            self.last_monitor_error = None
        if kind == "restored":
            self.session_restored = True
        if kind in ("active", "boost_active") and self.session_stopping:
            return
        if message:
            if kind == "warning":
                self.outcome = message
                if self.operation in ("session", "boost"):
                    self.session_stopping = True
                    self.set_busy(True)
            if kind == "monitor_error":
                self.latest_sample = None
                for metric in self.metrics.values():
                    metric.setText("—")
                self.refresh_tray_tooltip()
            if kind != "partial" or self.status_source in ("就绪。应用前会读取当前功耗限制。", "正在读取 EC 与实际功耗…"):
                self.set_status(message, preceding=self.outcome if kind == "restored" else None)
        if sample := report.get("telemetry"):
            self.latest_sample = sample
            if self.background_monitoring and self.operation in ("session", "boost") and kind == "sample":
                return
            self.display_telemetry(sample)
            if kind == "baseline":
                self.baseline = self.metrics["power"].text()
            if kind in ("active", "boost_active"):
                if kind == "boost_active":
                    self.boost_active = True
                    source = "强冷已开启 · 功耗限制 {baseline} · 保持官方档位"
                else:
                    self.active_payload = self.session_payload
                    source = "曲线已应用 · 应用前功耗 {baseline} · 保持官方档位"
                    if not self.automatic_apply:
                        self.remember_applied_curve()
                self.set_status(source, baseline=self.baseline)
                self.set_busy(False)
                if self.background_monitoring:
                    self.background_timer.start()

    def display_latest_sample(self):
        if self.latest_sample is not None:
            self.display_telemetry(self.latest_sample)

    def display_telemetry(self, sample):
        self.metrics["temperature"].setText(f"{sample['temperature']} °C")
        for key in ("main", "second"):
            value = sample[f"{key}Rpm"]
            self.metrics[key].setText(f"{value} RPM" if value >= 0 else "—")
        limits = sample.get("power")
        power = " / ".join(f"{limits[key] / 1000:g}" for key in ("spl", "slow", "fast")) + " W" if limits else "—"
        self.metrics["power"].setText(power)
        self.fan_linked = sample.get("fanLinked")
        self.refresh_support()
        self.refresh_tray_tooltip()

    def process_error(self, error):
        self.execution_log.event("backend-process-error", self.process.errorString())
        if error == QProcess.ProcessError.FailedToStart:
            self.set_status("无法启动硬件后台。请检查 backend 目录和管理员权限。")
            self.finish_operation(False)

    def finished(self, exit_code, exit_status):
        self.read_output()
        crashed = exit_status == QProcess.ExitStatus.CrashExit
        if crashed:
            self.set_status("硬件后台意外退出。请点恢复原厂以检查恢复记录。")
        self.finish_operation(exit_code == 0 and not crashed)

    def finish_operation(self, ok):
        finished = self.operation
        self.execution_log.event(f"{finished}-end", f"success={ok} restored={self.session_restored}")
        self.operation = None
        self.active_payload = None
        self.boost_active = False
        self.background_timer.stop()
        if self.pending_close:
            self.login_resume = False
            self.pending_close = False
            self.next_action = None
            self.set_busy(False)
            if ok or finished == "monitor":
                QTimer.singleShot(0, self.close)
            else:
                self.show_main()
            return
        if finished == "recover" and self.login_resume:
            self.login_resume = False
            if ok and self.session_restored and not self.outcome:
                if self.reapply_last_at_login():
                    return
            else:
                self.execution_log.event("auto-apply-aborted", "stock restore not confirmed")
        if self.next_action is not None:
            action, self.next_action = self.next_action, None
            if finished == "monitor" or (ok and self.session_restored and not self.outcome):
                self.start_process(*action)
                return
        self.set_busy(False)
        if finished in ("session", "boost", "recover"):
            QTimer.singleShot(0, self.start_monitor)

    def reapply_last_at_login(self):
        try:
            saved = self.read_last_curve()
        except OSError as error:
            self.execution_log.event("auto-apply-aborted", error)
            self.set_status("上次的曲线无法读取。请查看执行日志。")
            return False
        if not saved:
            self.execution_log.event("auto-apply-skipped", "no successfully applied curve saved")
            self.set_status("没有保存过成功应用的曲线。请先手动应用一次。")
            return False
        try:
            profile = editable_profile(tomllib.loads(saved))
            payload = {name: [asdict(point) for point in curve] for name, curve in zip(("main", "second"), profile[0])}
            if not self.has_current:
                self.plot.load(profile)
                self.edited()
        except (TypeError, ValueError) as error:
            self.execution_log.event("auto-apply-aborted", error)
            self.set_status("上次的曲线无法读取。请查看执行日志。")
            return False
        self.execution_log.event("auto-apply", "stock confirmed; no SMU power writes")
        self.start_process("session", payload, automatic=True)
        return True

    def read_last_curve(self):
        path, key = self.last_curve_location()
        if path is not None:
            return path.read_text(encoding="utf-8") if path.is_file() else ""
        return self.settings.value(key, "") if self.settings is not None else ""

    def last_curve_location(self):
        path = self.protected_curve
        if self.firmware and self.firmware["ec"] == "2.12":
            return (path.with_name(f"{path.stem}-212.toml") if path is not None else None), "lastAppliedCurve212"
        return path, "lastAppliedCurve"

    def remember_applied_curve(self):
        if self.settings is None:
            return
        saved = format_profile(*self.plot.curves, settings=zip(self.plot.anchors, self.plot.hysteresis))
        path, key = self.last_curve_location()
        try:
            if path is not None:
                path.parent.mkdir(exist_ok=True)
                staged = path.with_suffix(".new")
                staged.write_text(saved, encoding="utf-8")
                staged.replace(path)
            else:
                self.settings.setValue(key, saved)
                self.settings.sync()
                if self.settings.status() != QSettings.Status.NoError:
                    raise OSError(str(self.settings.status()))
        except OSError as error:
            self.execution_log.event("save-last-curve-failed", error)
        else:
            self.execution_log.event("last-curve-saved")

    def simulated_reading(self):
        return {"temperature": 47 + self.simulated_tick % 3, "mainRpm": 2450, "secondRpm": 1970, "fanLinked": True,
                "power": {"spl": 35000, "slow": 35000, "fast": 40000}}

    def simulated_sample(self):
        self.receive({"kind": "sample", "telemetry": self.simulated_reading()})
        self.simulated_tick += 1

    def simulated_start(self, *, reapply=False):
        if self.session_stopping:
            return
        if self.operation in ("session", "boost"):
            sample = self.simulated_reading()
            if not reapply:
                self.receive({"kind": "baseline", "telemetry": sample})
            self.receive({"kind": "boost_active" if self.operation == "boost" else "active", "telemetry": sample})
            if not reapply:
                self.simulated_timer.start(1000)
        elif self.operation == "recover":
            self.simulated_restore()

    def simulated_restore(self):
        self.receive({"kind": "restored", "message": "模拟恢复完成。"})
        self.finish_operation(True)

    def closeEvent(self, event):
        if self.operation is None:
            self.execution_log.event("window-closed")
            self.execution_log.close()
            self.tray.hide()
            event.accept()
            if self.quit_on_close:
                QTimer.singleShot(0, QApplication.instance().quit)
            return
        self.pending_close = True
        if self.operation == "monitor":
            self.stop_monitor()
        elif self.operation in ("session", "boost"):
            self.restore()
        event.ignore()


def main():
    parser = argparse.ArgumentParser()
    parser.add_argument("--simulate", action="store_true")
    parser.add_argument("--autostart", action="store_true")
    parser.add_argument("--resume-curve", action="store_true")
    parser.add_argument("--scheduled-login", action="store_true", help=argparse.SUPPRESS)
    parser.add_argument(ELEVATION_REQUESTED, action="store_true", help=argparse.SUPPRESS)
    args = parser.parse_args()
    elevation = request_manual_elevation(simulate=args.simulate, autostart=args.autostart,
                                         already_requested=args.elevation_requested, resume=args.resume_curve,
                                         scheduled=args.scheduled_login)
    if elevation is True:
        return 0
    app = QApplication(sys.argv)
    app.setQuitOnLastWindowClosed(False)
    app.setWindowIcon(QIcon(str(ICON)))
    app.setStyleSheet(UI)
    window = Window(args.simulate)
    if elevation is False:
        window.set_status("未获得管理员授权。已使用普通权限继续监测。")
    window.quit_on_close = True
    window.present(autostart=args.autostart, resume_curve=args.resume_curve, scheduled=args.scheduled_login)
    return app.exec()


if __name__ == "__main__":
    sys.exit(main())
