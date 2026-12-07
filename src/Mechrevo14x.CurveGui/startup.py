import ctypes
import os
from pathlib import Path
import subprocess
import sys
import winreg


RUN_KEY = r"Software\Microsoft\Windows\CurrentVersion\Run"
VALUE = "Mechrevo14x.CurveGui"
ELEVATION_REQUESTED = "--elevation-requested"


def app_command():
    executable = Path(sys.executable).resolve()
    if getattr(sys, "frozen", False):
        return [str(executable)]
    pythonw = executable.with_name("pythonw.exe")
    script = Path(__file__).with_name("app.py").resolve()
    return [str(pythonw if pythonw.is_file() else executable), str(script)]


def request_manual_elevation(*, simulate, autostart, already_requested):
    """Return True for a relaunch, False for read-only fallback, or None to proceed."""
    if simulate or autostart:
        return None
    shell = ctypes.WinDLL("shell32")
    if shell.IsUserAnAdmin():
        return None
    if already_requested:
        return False

    command = app_command()
    params = subprocess.list2cmdline(command[1:] + [ELEVATION_REQUESTED])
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

    def enabled(self):
        if self.simulate:
            return self.simulated_enabled
        try:
            with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY) as key:
                value, _ = winreg.QueryValueEx(key, VALUE)
                return bool(value)
        except FileNotFoundError:
            return False

    def set_enabled(self, enabled):
        if self.simulate:
            self.simulated_enabled = enabled
            return
        if enabled:
            command = app_command() + ["--autostart"]
            with winreg.CreateKeyEx(winreg.HKEY_CURRENT_USER, RUN_KEY, access=winreg.KEY_SET_VALUE) as key:
                winreg.SetValueEx(key, VALUE, 0, winreg.REG_SZ, subprocess.list2cmdline(command))
        else:
            try:
                with winreg.OpenKey(winreg.HKEY_CURRENT_USER, RUN_KEY, 0, winreg.KEY_SET_VALUE) as key:
                    winreg.DeleteValue(key, VALUE)
            except FileNotFoundError:
                pass
