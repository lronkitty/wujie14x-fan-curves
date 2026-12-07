# Wujie 14X Fan Curves

**English** · [简体中文](README.zh-CN.md)

A standalone Windows fan-curve editor for the Mechrevo Wujie 14X AMD with the Ryzen 7 8845HS (`WUJIE14XA`).

- Edit two 16-step embedded controller (EC) fan tables with draggable points, hysteresis, a fan-stop threshold, and presets.
- Edit and reapply curves while the app is running. The backend checks that factory control is restored before applying a new curve.
- See EC temperature, both fan speeds, and AMD SMU power limits. When minimized, the display refreshes every 10 seconds. Hover over the notification-area icon for temperature and both fan speeds.

## Download and install

1. Download the [Windows x64 installer ZIP](https://github.com/lronkitty/wujie14x-fan-curves/releases/download/v1.0.1/Wujie14X-FanCurves-1.0.1-windows-x64.zip) and extract all files to the same folder.
2. Run `Install-SigningCertificate.bat`. The script checks the files and asks whether to trust the project's self-signed certificate for your Windows account. If you confirm, it opens the installer after Windows accepts the certificate. The ZIP also includes a PowerShell version.
3. Open **Wujie 14X Fan Curves** from the Start menu.

The standalone app requires the Mechrevo OEM driver and PawnIO for hardware access. Rem0o Fan Control is optional and is only needed for the plugin below. The tested hardware configuration is the `WUJIE14XA` with a `WUJIE14-GX4HRXL` motherboard, BIOS `N.1.13MRO14`, and EC `1.32`. Applying a curve requires administrator access, AC power, the OEM Balanced profile, boost off, and the OEM services running. Use `--simulate` to try the interface without accessing hardware. Independent fan response and the reapply flow on real hardware still need verification. [Release notes](RELEASE.md) · [Hardware validation](hardware-validation-plan.md) · [Standalone app guide](src/Mechrevo14x.CurveGui/README.md)

## Build from source

Use Windows, Python 3.13, and the .NET 10 SDK. The installer build also uses Inno Setup. See the guide for packaging and signing instructions. The smoke test runs with simulated telemetry. [Standalone app build guide](src/Mechrevo14x.CurveGui/README.md) · [Release dependency versions and source](installer/RUNTIME-SOURCES.md)

```powershell
python -m pip install -r src/Mechrevo14x.CurveGui/requirements.txt pyinstaller==6.18.0
python tests/curve-gui-smoke.py
.\build-curve-gui.ps1
```

## Optional plugin and boost command

| Tool | Purpose |
| --- | --- |
| `FanControl.Mechrevo14x.dll` | Plugin for Rem0o Fan Control V287 x64 (.NET Framework 4.8). Adds two RPM sensors and a shared boost duty-cycle control. |
| `Mechrevo14x.Boost.exe` | Standalone OEM boost command. Supports `status`, `on`, `off`, and `toggle`. Running it without arguments toggles boost. |

The plugin reports both RPM readings through the OEM driver. Its control percentage is the fraction of time that the shared OEM boost is active. At 0% the EC resumes automatic fan control. At 100% boost stays on. A read-only RPM display and a single boost toggle have been observed on the target system. Continuous duty-cycle control and the physical mapping of the second RPM channel still need verification. [Hardware validation](hardware-validation-plan.md)

Build the plugin with the API DLL from the V287 .NET Framework 4.8 package. Both scripts run the corresponding mock tests. Copy the built plugin DLL from `artifacts/` to Fan Control's `Plugins` folder. If the RPM cards are missing, clear **Hide fan speed cards** and check the **Speeds** section or **Settings → Sensors**. [Fan Control V287](https://github.com/Rem0o/FanControl.Releases/releases/tag/V287)

```powershell
.\build.ps1 -FanControlApiDll 'C:\path\FanControl.Plugins.dll'
.\build-boost.ps1
.\artifacts\Mechrevo14x.Boost.exe status
```

## Dependencies and research credits

### Projects used by the application or its build

- **LibreHardwareMonitorLib 0.9.6** supplies Ryzen SMU telemetry and the signed module. The module uses the installed **PawnIO** driver. The backend uses the installed Mechrevo OEM driver for EC temperature, RPM, and fan tables. [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) · [PawnIO](https://pawnio.eu/)
- **PyQt6** provides the GUI, **PyInstaller** packages the application, and **Inno Setup** builds the Windows installer. [PyQt6](https://riverbankcomputing.com/software/pyqt/) · [PyInstaller](https://pyinstaller.org/) · [Inno Setup](https://jrsoftware.org/inno-setup)
- **Rem0o Fan Control Plugin API** provides the interface used by the optional RPM and boost plugin. [Plugin API](https://github.com/Rem0o/FanControl.Releases/wiki/Plugins)

### References used for implementation and validation

- **w568w's Wujie 14XA reverse-engineering notes** document the same model's OEM control center and ACPI/EC calls. **mech-forza-control** was used to cross-check the 16-step table format, Custom mode, and boost behavior. [Wujie 14XA reverse engineering](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) · [mech-forza-control](https://github.com/minortex/mech-forza-control)
- **RyzenAdj** provided the Hawk Point MP1 mailbox, power commands, and SMU field reference. **ec_reverse** helped explain how activating an EC curve can affect firmware power limits. [RyzenAdj](https://github.com/FlyGoat/RyzenAdj) · [ec_reverse](https://github.com/minortex/ec_reverse)
- **wujie14X-Linux-Driver** provided Linux hardware and OEM behavior notes for cross-checking the model. [wujie14X-Linux-Driver](https://github.com/LongSang01/wujie14X-Linux-Driver)

[Project license](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Installer runtime sources and licenses](installer/RUNTIME-SOURCES.md)
