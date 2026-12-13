import os
from pathlib import Path
import sys
from tempfile import TemporaryDirectory
from unittest.mock import patch

os.environ["QT_QPA_PLATFORM"] = "offscreen"
root = Path(__file__).resolve().parents[1]
sys.path.insert(0, str(root / "src" / "Mechrevo14x.CurveGui"))

from PyQt6.QtTest import QTest
from PyQt6.QtCore import QLocale, QSettings, Qt
from PyQt6.QtWidgets import QApplication, QMessageBox, QPushButton
from app import DEFAULT, ICON, UI, Window
from curve_model import Anchor, fit_curve, load_editable, load_profile, save_profile, stop_transition
from language import system_language
from presets import PRESETS, builtin_profile
from startup import Startup, request_manual_elevation

app = QApplication([])
app.setStyleSheet(UI)
with patch.object(QLocale, "system") as locale:
    locale.return_value.uiLanguages.return_value = ["en-AU", "zh-Hans-CN"]
    window = Window(simulate=True)
    locale.return_value.uiLanguages.return_value = ["fr-FR", "zh-Hant-TW", "en-AU"]
    assert system_language() == "zh"
    locale.return_value.uiLanguages.return_value = ["de-DE"]
    assert system_language() == "en"
window.show()
QTest.qWait(120)
assert window.languages.currentData() == "en" and window.apply_button.text() == "Apply curve"
assert ICON.is_file() and not window.windowIcon().isNull()
assert [action.text() for action in window.preset_menu.actions()[:3]] == ["Quiet cooling", "Standard cooling", "Aggressive cooling"]
for name, off, full in (("quiet", 39, 85), ("standard", 34, 78), ("aggressive", 30, 70), ("super-aggressive", 30, 56)):
    curves, _ = builtin_profile(name, root)
    assert all(len(curve) == 16 and curve[0].down == off and curve[-1].up == full for curve in curves)
with patch("startup.winreg.CreateKeyEx"), patch("startup.winreg.SetValueEx") as setter:
    Startup().set_enabled(True)
    assert setter.call_args.args[-1].endswith(" --autostart")
    Startup().set_enabled(True, resume=True)
    assert setter.call_args.args[-1].endswith(" --autostart --resume-curve")
with patch("startup.ctypes.WinDLL") as load_shell:
    assert request_manual_elevation(simulate=True, autostart=False, already_requested=False) is None
    assert request_manual_elevation(simulate=False, autostart=True, already_requested=False) is None
    assert request_manual_elevation(simulate=False, autostart=True, already_requested=False, scheduled=True) is None
    load_shell.assert_not_called()
    shell = load_shell.return_value
    shell.IsUserAnAdmin.return_value = 1
    assert request_manual_elevation(simulate=False, autostart=False, already_requested=True) is None
    shell.IsUserAnAdmin.return_value = 0
    assert request_manual_elevation(simulate=False, autostart=False, already_requested=True) is False
    shell.ShellExecuteW.assert_not_called()
    with patch("startup.app_command", return_value=[r"C:\Program Files\Fan Curves\Fan Curves.exe"]):
        shell.ShellExecuteW.return_value = 42
        assert request_manual_elevation(simulate=False, autostart=False, already_requested=False) is True
        shell.ShellExecuteW.assert_called_once_with(None, "runas", r"C:\Program Files\Fan Curves\Fan Curves.exe",
                                                  "--elevation-requested", r"C:\Program Files\Fan Curves", 1)
        shell.ShellExecuteW.return_value = 5
        assert request_manual_elevation(simulate=False, autostart=False, already_requested=False) is False
        assert request_manual_elevation(simulate=False, autostart=True, already_requested=False, resume=True) is False
        assert shell.ShellExecuteW.call_args.args[3] == "--autostart --resume-curve --elevation-requested"
assert window.metrics["temperature"].text() == "47 °C" and "Fans linked" in window.support.text()
assert window.operation == "monitor"
window.receive({"kind": "firmware", "firmware": {"bios": "N.1.14MRO50", "ec": "2.12", "canControl": False}})
assert "2.12" in window.support.text() and "Read-only monitoring" in window.support.text()
assert not window.apply_button.isEnabled() and not window.boost_button.isEnabled() and not window.restore_button.isEnabled()
window.apply()
window.restore()
assert window.operation == "monitor"
window.receive({"kind": "firmware", "firmware": {"bios": "N.1.14MRO50", "ec": "2.12", "canControl": True, "canBoost": False}})
assert window.apply_button.isEnabled() and window.restore_button.isEnabled() and not window.boost_button.isEnabled()
window.toggle_boost()
assert window.operation == "monitor"
assert window.last_curve_location()[1] == "lastAppliedCurve212"
window.receive({"kind": "firmware", "firmware": {"bios": "N.1.13MRO14", "ec": "1.32", "canControl": True}})
assert window.apply_button.isEnabled() and window.boost_button.isEnabled()
assert window.last_curve_location()[1] == "lastAppliedCurve"
window.set_status("等待应用。当前保持原厂自动控制。")
assert all(button.text() != "Read status" for button in window.findChildren(QPushButton))
QTest.qWait(1050)
assert window.metrics["temperature"].text() == "48 °C"
assert "48 °C" in window.tray.toolTip() and "2450 RPM" in window.tray.toolTip() and "1970 RPM" in window.tray.toolTip()
window.showMinimized()
QTest.qWait(50)
assert window.background_monitoring and window.simulated_timer.interval() == 10000
background_tick = window.simulated_tick
QTest.qWait(1100)
assert window.simulated_tick == background_tick
window.show_main()
QTest.qWait(50)
assert not window.background_monitoring and window.simulated_timer.interval() == 1000
assert window.simulated_tick == background_tick + 1
window.languages.setCurrentIndex(window.languages.findData("zh"))
assert window.apply_button.text() == "应用曲线" and "风扇联动" in window.support.text()
window.languages.setCurrentIndex(window.languages.findData("en"))
assert window.apply_button.text() == "Apply curve" and "Ready to simulate" in window.status.text()
window.set_status("就绪。应用前会读取当前功耗限制。")
window.receive({"kind": "partial", "message": "已读取温度与转速。读取 SMU 功耗限制需要管理员权限。",
                "telemetry": {"temperature": 48, "mainRpm": 2100, "secondRpm": 35, "fanLinked": True}})
assert window.metrics["main"].text() == "2100 RPM" and window.metrics["power"].text() == "—"
assert "administrator" in window.status.text()
main, second = window.current_curves()
assert len(main) == len(second) == 16
assert main[0].down == second[0].down == 30
assert main[-1].up == second[-1].up == 56
assert window.preset_menu.actions()[3].text() == "Super Aggressive"
assert (main[1].duty, second[1].duty) == (30, 29)
assert main[-1].duty == second[-1].duty == 100
assert window.stop_spin.value() == 30 and stop_transition(main) == (30, 35, 30)
count = len(window.plot.anchors[0])
QTest.mouseClick(window.plot, Qt.MouseButton.LeftButton, pos=window.plot.coordinates(27, 0).toPoint())
assert len(window.plot.anchors[0]) == count and window.current_curves()[0] == main
window.stop_spin.setValue(31)
assert stop_transition(window.current_curves()[0]) == (31, 35, 30)
assert window.current_curves()[1] == second
with TemporaryDirectory() as directory:
    path = Path(directory) / "stop-zone.toml"
    settings = list(zip(window.plot.anchors, window.plot.hysteresis))
    save_profile(path, *window.current_curves(), settings=settings)
    loaded_curves, loaded_settings = load_editable(path)
    assert stop_transition(loaded_curves[0]) == (31, 35, 30)
    assert loaded_settings[0] == settings[0]
window.load_curve(DEFAULT)
zero_anchor = fit_curve([Anchor(20, 0), Anchor(35, 30), Anchor(70, 100)], 5, stop_below=30)
assert stop_transition(zero_anchor) == (30, 35, 30)
assert not any(0 < point.duty < 30 for point in zero_anchor)
with TemporaryDirectory() as directory:
    path = Path(directory) / "curve.toml"
    save_profile(path, main, second)
    assert load_profile(path) == load_profile(DEFAULT)

fitted = fit_curve([Anchor(35, 30), Anchor(53, 50), Anchor(67, 99), Anchor(70, 100)], 5)
assert len(fitted) == 16 and fitted[0].down == 30 and fitted[-1].up == 70
assert all(point.duty < 100 for point in fitted[:-1])
assert next(point.duty for point in fitted if point.up == 53) == 50
with TemporaryDirectory() as directory:
    path = Path(directory) / "edited.toml"
    anchors = [Anchor(35, 30), Anchor(53, 50), Anchor(67, 99), Anchor(70, 100)]
    save_profile(path, fitted, fitted, settings=[(anchors, 5), (anchors, 5)])
    curves, settings = load_editable(path)
    assert curves == (fitted, fitted) and settings == [(anchors, 5), (anchors, 5)]
narrow = fit_curve([Anchor(250, 30), Anchor(254, 100)], 9)
assert len(narrow) == 16 and narrow[-1].up == 254
assert next(point.up for point in narrow if point.duty) == 250
for invalid in ([Anchor(35, 30), Anchor(45, 30)], [Anchor(35, 30), Anchor(45, 29)]):
    try:
        fit_curve(invalid, 5)
    except ValueError:
        pass
    else:
        raise AssertionError("Non-ascending anchors were accepted")

original_count = len(window.plot.anchors[0])
new_point = window.plot.coordinates(36, 75).toPoint()
QTest.mouseClick(window.plot, Qt.MouseButton.LeftButton, pos=new_point)
assert len(window.plot.anchors[0]) == original_count + 1
edited, untouched = window.current_curves()
assert edited != main and untouched == second
actual_point = next(point for point in window.plot.anchors[0] if point.temperature == 36)
position = window.plot.coordinates(actual_point.temperature, actual_point.duty).toPoint()
QTest.mousePress(window.plot, Qt.MouseButton.LeftButton, pos=position)
QTest.mouseMove(window.plot, window.plot.coordinates(37, 34).toPoint())
QTest.mouseRelease(window.plot, Qt.MouseButton.LeftButton)
assert any(point.temperature == 37 for point in window.plot.anchors[0])
actual_point = next(point for point in window.plot.anchors[0] if point.temperature == 37)
QTest.mousePress(window.plot, Qt.MouseButton.LeftButton,
                 pos=window.plot.coordinates(actual_point.temperature, actual_point.duty).toPoint())
QTest.mouseMove(window.plot, window.plot.coordinates(1, 0).toPoint())
QTest.mouseRelease(window.plot, Qt.MouseButton.LeftButton)
assert window.plot.anchors[0][1].temperature == window.plot.anchors[0][0].temperature + 1
assert window.plot.anchors[0][1].duty == window.plot.anchors[0][0].duty + 1
actual_point = window.plot.anchors[0][1]
QTest.mousePress(window.plot, Qt.MouseButton.LeftButton,
                 pos=window.plot.coordinates(actual_point.temperature, actual_point.duty).toPoint())
QTest.mouseMove(window.plot, window.plot.coordinates(100, 100).toPoint())
QTest.mouseRelease(window.plot, Qt.MouseButton.LeftButton)
assert window.plot.anchors[0][1].temperature == window.plot.anchors[0][2].temperature - 1
assert window.plot.anchors[0][1].duty == window.plot.anchors[0][2].duty - 1
actual_point = window.plot.anchors[0][1]
QTest.mouseClick(window.plot, Qt.MouseButton.RightButton,
                 pos=window.plot.coordinates(actual_point.temperature, actual_point.duty).toPoint())
assert len(window.plot.anchors[0]) == original_count
assert actual_point not in window.plot.anchors[0] and window.plot.anchors[0][0] == Anchor(35, 30)
window.load_curve(DEFAULT)
window.apply_button.click()
QTest.qWait(100)
assert window.operation == "session" and "35 / 35 / 40 W" in window.status.text()
assert window.plot.isEnabled() and not window.apply_button.isEnabled()
assert not window.boost_button.isEnabled()
window.choose_fan(1)
assert not window.apply_button.isEnabled()
window.choose_fan(0)
window.stop_spin.setValue(31)
assert window.apply_button.isEnabled()
window.load_curve(DEFAULT)
assert not window.apply_button.isEnabled()
window.stop_spin.setValue(31)
updated = window.curve_payload()
assert window.active_payload != updated
window.apply_button.click()
assert not window.apply_button.isEnabled() and "retaining the original stock table" in window.status.text()
assert window.operation == "session" and not window.session_stopping and window.next_action is None
QTest.qWait(200)
assert window.operation == "session" and window.active_payload == updated
assert window.plot.isEnabled() and not window.apply_button.isEnabled()
window.showMinimized()
QTest.qWait(50)
assert window.background_timer.isActive() and window.background_timer.interval() == 10000
assert window.simulated_timer.interval() == 1000
visible_tip = window.tray.toolTip()
incoming = dict(window.simulated_reading(), temperature=63, mainRpm=3000, secondRpm=2900)
window.receive({"kind": "sample", "telemetry": incoming})
assert window.tray.toolTip() == visible_tip
window.background_timer.timeout.emit()
assert all(value in window.tray.toolTip() for value in ("63 °C", "3000 RPM", "2900 RPM"))
window.show_main()
assert not window.background_timer.isActive()
window.languages.setCurrentIndex(window.languages.findData("zh"))
assert "曲线已应用" in window.status.text() and "35 / 35 / 40 W" in window.status.text()
assert "主风扇" in window.tray.toolTip()
window.stop_spin.setValue(32)
window.apply_button.click()
QTest.qWait(100)
assert window.operation == "session" and window.active_payload == window.curve_payload()
window.restore()
QTest.qWait(100)
assert "恢复完成" in window.status.text() and window.apply_button.isEnabled()
assert window.operation == "monitor" and window.simulated_timer.isActive()

# Boost uses a separate monitored session and excludes curve writes until restored.
window.receive({"kind": "firmware", "firmware": {"bios": "N.1.14MRO50", "ec": "2.12", "canControl": True, "canBoost": True}})
assert window.boost_button.isEnabled() and "7 秒" in window.boost_button.toolTip()
window.boost_button.click()
QTest.qWait(100)
assert window.operation == "boost" and window.boost_active and not window.apply_button.isEnabled()
assert window.boost_button.text() == "关闭强冷" and "35 / 35 / 40 W" in window.status.text()
window.boost_button.click()
QTest.qWait(100)
assert window.operation == "monitor" and not window.boost_active and window.apply_button.isEnabled()
window.boost_button.click()
QTest.qWait(100)
window.receive({"kind": "warning", "message": "强冷期间功耗偏离基线，正在关闭强冷。"})
assert not window.boost_button.isEnabled() and not window.apply_button.isEnabled()
window.simulated_restore()
QTest.qWait(50)
assert window.operation == "monitor" and "功耗偏离基线" in window.status.text()
window.apply()
QTest.qWait(100)
window.close()
QTest.qWait(180)
assert window.operation is None and not window.isVisible()
window.show()
window.boost_button.click()
QTest.qWait(100)
assert window.operation == "boost" and window.boost_active
window.close()
QTest.qWait(150)
assert window.operation is None and not window.boost_active and not window.isVisible()
with TemporaryDirectory() as directory:
    language_path = str(Path(directory) / "language.ini")
    with patch("app.system_language", return_value="zh"):
        initial = Window(simulate=True, settings=QSettings(language_path, QSettings.Format.IniFormat))
    assert initial.apply_button.text() == "应用曲线"
    assert QSettings(language_path, QSettings.Format.IniFormat).value("language") == "zh"
    with patch("app.system_language", return_value="en") as detect:
        stored = Window(simulate=True, settings=QSettings(language_path, QSettings.Format.IniFormat))
        detect.assert_not_called()
    assert stored.language == "zh"
    stored.languages.setCurrentIndex(stored.languages.findData("en"))
    with patch("app.system_language", return_value="zh"):
        changed = Window(simulate=True, settings=QSettings(language_path, QSettings.Format.IniFormat))
    assert changed.apply_button.text() == "Apply curve"
    for item in (initial, stored, changed):
        item.close()

    settings = QSettings(str(Path(directory) / "prefs.ini"), QSettings.Format.IniFormat)
    with patch("app.system_language", return_value="en"):
        first = Window(simulate=True, settings=settings)
    assert first.language == "en"
    first.languages.setCurrentIndex(1)
    first.startup_action.trigger()
    first.start_tray_action.trigger()
    first.minimize_action.trigger()
    assert first.startup.enabled() and first.start_in_tray and not first.minimize_to_tray
    first.load_preset("quiet", "静音散热")
    with patch("app.QInputDialog.getText", return_value=("My curve", True)):
        first.save_preset()
    with patch("app.QInputDialog.getText", return_value=("Keep me", True)):
        first.save_preset()
    saved_curves = first.current_curves()
    settings.sync()
    reopened = Window(simulate=True, settings=settings)
    assert reopened.curve_payload() == first.curve_payload() and reopened.plot.anchors == first.plot.anchors
    assert settings.value("current") and not settings.value("lastAppliedCurve")
    assert reopened.language == "zh" and reopened.apply_button.text() == "应用曲线"
    assert reopened.start_in_tray and not reopened.minimize_to_tray
    assert any(action.text() == "My curve" for action in reopened.preset_menu.actions())
    reopened.load_preset("My curve")
    assert reopened.current_curves() == saved_curves
    delete_action = next(action for action in reopened.preset_menu.actions() if action.text() == "删除自定义预设")
    choices = {action.text(): action for action in delete_action.menu().actions()}
    assert set(choices) == {"My curve", "Keep me"}
    with patch("app.QMessageBox.question", return_value=QMessageBox.StandardButton.No):
        choices["My curve"].trigger()
    assert "My curve" in reopened.library.items
    with patch("app.QMessageBox.question", return_value=QMessageBox.StandardButton.Yes):
        choices["My curve"].trigger()
    assert "My curve" not in reopened.library.items and reopened.current_curves() == saved_curves
    assert "已删除预设 My curve" in reopened.status.text()
    reopened_again = Window(simulate=True, settings=QSettings(settings.fileName(), QSettings.Format.IniFormat))
    assert set(reopened_again.library.items) == {"Keep me"}
    assert [action.text() for action in reopened_again.preset_menu.actions()[:3]] == ["静音散热", "标准散热", "积极散热"]
    reopened_again.close()

    settings.setValue("resumeAtLogin", True)
    log_path = Path(directory) / "execution.log"
    no_saved = Window(simulate=True, settings=settings, log_path=log_path)
    no_saved.present(autostart=True, resume_curve=True)
    for _ in range(50):
        if no_saved.operation == "monitor":
            break
        QTest.qWait(20)
    assert no_saved.operation == "monitor" and "auto-apply-skipped" in log_path.read_text(encoding="utf-8")
    no_saved.open_execution_log()
    no_saved.execution_log.event("live-log-test")
    QTest.qWait(1200)
    assert "live-log-test" in no_saved.log_view.toPlainText()
    no_saved.log_dialog.close()
    assert not no_saved.log_timer.isActive()
    no_saved.close()
    QTest.qWait(50)

    first.apply()
    QTest.qWait(100)
    assert settings.value("lastAppliedCurve")
    first.restore()
    QTest.qWait(100)
    applied = settings.value("lastAppliedCurve")
    reopened.load_curve(DEFAULT)
    reopened.hysteresis.setValue(4)
    draft = reopened.curve_payload()
    assert draft != first.curve_payload()
    resumed = Window(simulate=True, settings=settings, log_path=log_path)
    resumed.present(autostart=True, scheduled=True)
    for _ in range(50):
        if resumed.active_payload is not None:
            break
        QTest.qWait(20)
    assert resumed.automatic_apply and resumed.active_payload == first.curve_payload()
    assert resumed.curve_payload() == draft and resumed.apply_button.isEnabled()
    assert settings.value("lastAppliedCurve") == applied
    log = log_path.read_text(encoding="utf-8")
    assert log.index("recover-restored") < log.index("auto-apply stock confirmed") < log.index("session-active")
    resumed.close()
    QTest.qWait(100)

    failed = Window(simulate=True, settings=settings, log_path=log_path)
    with patch.object(failed, "simulated_restore", side_effect=lambda: failed.finish_operation(False)):
        failed.present(autostart=True, resume_curve=True)
        for _ in range(50):
            if failed.operation == "monitor":
                break
            QTest.qWait(20)
    assert failed.operation == "monitor" and failed.active_payload is None
    assert "auto-apply-aborted stock restore not confirmed" in log_path.read_text(encoding="utf-8")
    failed.close()
    QTest.qWait(50)
print("Startup, presets, monitoring, graphical ordering, bilingual preferences, apply, reapply, boost and restore passed.")
