import ctypes
import hashlib
import json
import os
from pathlib import Path
import subprocess
import sys
import winreg


RUN_KEY = r"Software\Microsoft\Windows\CurrentVersion\Run"
VALUE = "Mechrevo14x.CurveGui"
ELEVATION_REQUESTED = "--elevation-requested"


def is_admin():
    return bool(ctypes.windll.shell32.IsUserAnAdmin())


def protected_state_path():
    if not getattr(sys, "frozen", False):
        return None
    buffer = ctypes.create_unicode_buffer(260)
    if ctypes.windll.shell32.SHGetFolderPathW(None, 0x26, None, 0, buffer) != 0:
        return None
    install = Path(buffer.value) / "Wujie 14X Fan Curves"
    if Path(sys.executable).parent != install:
        return None
    state = install / "state"
    if any(path.is_symlink() or path.is_junction() for path in (install, state)):
        raise OSError("The protected application state path is redirected.")
    return state


def protected_curve_path(state):
    name = ctypes.create_unicode_buffer(1024)
    length = ctypes.c_ulong(len(name))
    if not ctypes.windll.secur32.GetUserNameExW(2, name, ctypes.byref(length)):
        raise OSError("Could not identify the signed-in Windows account.")
    account_hash = hashlib.sha256(name.value.lower().encode("utf-8")).hexdigest()
    return state / f"last-curve-{account_hash}.toml"


def app_command():
    executable = Path(sys.executable).resolve()
    if getattr(sys, "frozen", False):
        return [str(executable)]
    pythonw = executable.with_name("pythonw.exe")
    script = Path(__file__).with_name("app.py").resolve()
    return [str(pythonw if pythonw.is_file() else executable), str(script)]


def request_manual_elevation(*, simulate, autostart, already_requested, resume=False, scheduled=False):
    """Return True for a relaunch, False for read-only fallback, or None to proceed."""
    if simulate or scheduled or (autostart and not resume):
        return None
    shell = ctypes.WinDLL("shell32")
    if shell.IsUserAnAdmin():
        return None
    if already_requested:
        return False

    command = app_command()
    flags = ["--autostart", "--resume-curve"] if autostart and resume else []
    params = subprocess.list2cmdline(command[1:] + flags + [ELEVATION_REQUESTED])
    execute = shell.ShellExecuteW
    execute.argtypes = (ctypes.c_void_p, ctypes.c_wchar_p, ctypes.c_wchar_p,
                        ctypes.c_wchar_p, ctypes.c_wchar_p, ctypes.c_int)
    execute.restype = ctypes.c_void_p
    # Start a fresh PyInstaller instance across the elevation boundary.
    key = "PYINSTALLER_RESET_ENVIRONMENT"
    previous = os.environ.get(key)
    os.environ[key] = "1"
    try:
        return (execute(None, "runas", command[0], params, str(Path(command[0]).parent), 1) or 0) > 32
    finally:
        if previous is None:
            os.environ.pop(key, None)
        else:
            os.environ[key] = previous


class Startup:
    def __init__(self, simulate=False):
        self.simulate = simulate
        self.simulated_enabled = False

    def login_task(self, operation):
        state = protected_state_path()
        if state is None:
            return False
        backend = state.parent / "backend" / "Mechrevo14x.CurveControl.exe"
        try:
            result = subprocess.run([str(backend), f"login-{operation}"], capture_output=True,
                                    encoding="utf-8", creationflags=subprocess.CREATE_NO_WINDOW, timeout=10)
            report = json.loads(result.stdout)
        except (subprocess.SubprocessError, ValueError) as error:
            raise OSError("Windows login task did not respond.") from error
        if result.returncode:
            raise OSError(report.get("message") or "Windows login task configuration failed.")
        return report.get("kind") == "login_enabled"

    def enabled(self):
        if self.simulate:
            return self.simulated_enabled
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY) as key:
                value, _ = winreg.QueryValueEx(key, VALUE)
                return bool(value)
        except FileNotFoundError:
            return False

    def set_enabled(self, enabled, *, resume=False):
        if self.simulate:
            self.simulated_enabled = enabled
            return
        if enabled:
            command = app_command() + ["--autostart"]
            if resume:
                command.append("--resume-curve")
            with winreg.CreateKeyEx(winreg.HKEY_CURRENT_USER, RUN_KEY, access=winreg.KEY_SET_VALUE) as key:
                winreg.SetValueEx(key, VALUE, 0, winreg.REG_SZ, subprocess.list2cmdline(command))
        else:
            try:
                with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY, 0, winreg.KEY_SET_VALUE) as key:
                    winreg.DeleteValue(key, VALUE)
            except FileNotFoundError:
                pass
