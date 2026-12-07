# Wujie 14X Fan Curves

**English** · [简体中文](README.zh-CN.md)

A standalone Windows fan-curve editor for the Mechrevo Wujie 14X AMD with the Ryzen 7 8845HS (`WUJIE14XA`).

- Edit two 16-step embedded controller (EC) fan tables with draggable points, hysteresis, a fan-stop threshold, and presets.
- Edit and reapply curves while the app is running. The backend checks that factory control is restored before applying a new curve.
- See EC temperature, both fan speeds, and AMD SMU power limits. When minimized, the display refreshes every 10 seconds. Hover over the notification-area icon for temperature and both fan speeds.

## Download and install

1. Download the [Windows x64 installer ZIP](https://github.com/lronkitty/wujie14x-fan-curves/releases/latest) and extract all files to the same folder.
2. Run `Install-SigningCertificate.bat`. The script checks the files and asks whether to trust the project's self-signed certificate for your Windows account. If you confirm, it opens the installer after Windows accepts the certificate. The ZIP also includes a PowerShell version.
3. Open **Wujie 14X Fan Curves** from the Start menu.

The standalone app requires the Mechrevo OEM driver and PawnIO for hardware access. The tested hardware configuration is the `WUJIE14XA` with a `WUJIE14-GX4HRXL` motherboard, BIOS `N.1.13MRO14`, and EC `1.32`. Applying a curve requires administrator access, AC power, the OEM Balanced profile, boost off, and the OEM services running. Use `--simulate` to try the interface without accessing hardware. Independent fan response and the reapply flow on real hardware still need verification. [Release notes](RELEASE.md) · [Hardware validation](hardware-validation-plan.md) · [Standalone app guide](src/Mechrevo14x.CurveGui/README.md)

## Build from source

Use Windows, Python 3.13, and the .NET 10 SDK. The installer build also uses Inno Setup. See the guide for packaging and signing instructions. The smoke test runs with simulated telemetry. [Standalone app build guide](src/Mechrevo14x.CurveGui/README.md) · [Release dependency versions and source](installer/RUNTIME-SOURCES.md)

```powershell
python -m pip install -r src/Mechrevo14x.CurveGui/requirements.txt pyinstaller==6.18.0
python tests/curve-gui-smoke.py
.\build-curve-gui.ps1
```

## Manual fan boost

Click **Turn on boost** for an OEM boost session. Click **Turn off boost** to return control to the EC. Restore the stock curve before enabling boost. Boost only changes the OEM boost bit and monitors the original SPL, sPPT, and fPPT. The app attempts to turn boost off if the limits, operating mode, or protection state change.

## Dependencies and research credits

### Projects used by the application or its build

- **LibreHardwareMonitorLib 0.9.6** supplies Ryzen SMU telemetry and the signed module. The module uses the installed **PawnIO** driver. The backend uses the installed Mechrevo OEM driver for EC temperature, RPM, and fan tables. [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) · [PawnIO](https://pawnio.eu/)
- **PyQt6** provides the GUI, **PyInstaller** packages the application, and **Inno Setup** builds the Windows installer. [PyQt6](https://riverbankcomputing.com/software/pyqt/) · [PyInstaller](https://pyinstaller.org/) · [Inno Setup](https://jrsoftware.org/inno-setup)

### References used for implementation and validation

- **w568w's Wujie 14XA reverse-engineering notes** document the same model's OEM control center and ACPI/EC calls. **mech-forza-control** was used to cross-check the 16-step table format, Custom mode, and boost behavior. [Wujie 14XA reverse engineering](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) · [mech-forza-control](https://github.com/minortex/mech-forza-control)
- **RyzenAdj** provided the Hawk Point MP1 mailbox, power commands, and SMU field reference. **ec_reverse** helped explain how activating an EC curve can affect firmware power limits. [RyzenAdj](https://github.com/FlyGoat/RyzenAdj) · [ec_reverse](https://github.com/minortex/ec_reverse)
- **wujie14X-Linux-Driver** provided Linux hardware and OEM behavior notes for cross-checking the model. [wujie14X-Linux-Driver](https://github.com/LongSang01/wujie14X-Linux-Driver)

[Project license](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Installer runtime sources and licenses](installer/RUNTIME-SOURCES.md)
