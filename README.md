# Wujie 14X Fan Curves

**English** · [简体中文](README.zh-CN.md)

A standalone Windows fan-curve editor for the Mechrevo Wujie 14X AMD with the Ryzen 7 8845HS (`WUJIE14XA`).

- Edit two 16-step embedded controller (EC) fan tables with draggable points, hysteresis, a fan-stop threshold, and presets.
- Edit and reapply curves in the same session. The backend keeps the factory snapshot it captured before the first application.
- See EC temperature, both fan speeds, and AMD SMU power limits. When minimized, the display refreshes every 10 seconds. Hover over the notification-area icon for temperature and both fan speeds.
- On first launch, the app follows Windows display-language preferences. Later launches use the saved language.

**Super Aggressive** is the default editor preset when no draft exists. Both fans have a 30°C stop threshold, start at 35°C (30% main, 29% second) and reach a 100% request at 56°C. Edits are saved as `current`. Loading a preset does not apply it. Login resume uses the last successfully applied curve.

## Download and install

1. Download the [Windows x64 installer ZIP](https://github.com/lronkitty/wujie14x-fan-curves/releases/latest) and extract all files to the same folder.
2. Run `Install-SigningCertificate.bat`. The script checks the files and asks whether to trust the project's self-signed certificate for your Windows account. If you confirm, it opens the installer after Windows accepts the certificate. The ZIP also includes a PowerShell version.
3. Open **Wujie 14X Fan Curves** from the Start menu.

## Firmware compatibility

The app requires the installed Mechrevo OEM driver and PawnIO. It detects the model, motherboard, BIOS, and EC version at startup and selects the matching profile for the `WUJIE14XA` with a `WUJIE14-GX4HRXL` motherboard. Unrecognized combinations are blocked before hardware access.

| BIOS | EC | Available controls |
| --- | --- | --- |
| `N.1.13MRO14` | `1.32` | Existing curve control and manual OEM boost. AC power is required. |
| `N.1.14MRO50` | `2.12` | Curve control and short manual OEM boost, with power-limit monitoring and automatic rollback on deviation. |

**EC 2.12 recovery at sign-in (v1.1.6)** — On AC power in Balanced mode, the app checks the full 96-byte table before writing. It recognizes both standby patterns, the observed factory table and one specific mixed table left by earlier recovery behavior. When the EC is no longer using a custom curve and the state and power checks pass, the app archives the stale record without rewriting the table. Login resume can then apply the last successful curve. If recovery stops, keep the record and check **Settings → Open execution log**. The mixed-table recovery path was tested in simulation only.

Applying a curve requires administrator access, the OEM Balanced profile, boost off, and the OEM services running. On EC 2.12, the app reads SPL, sPPT, and fPPT, leaves the limits and thermal protection in place, and restores factory fan control from the same machine’s EC 2.12 snapshot. Apply a curve successfully once on EC 2.12 before using login auto-apply. Open **Settings → Open execution log** for startup, application, and recovery results.

A standalone probe verified short EC 2.12 curve activation and factory recovery on the target laptop. During the AC test, SPL, sPPT, and fPPT stayed at 45 / 45 / 50 W. The release build was verified through read-only hardware checks and simulation. Use `--simulate` to try the interface without hardware access. [Release notes](RELEASE.md) · [Hardware validation](hardware-validation-plan.md) · [Standalone app guide](src/Mechrevo14x.CurveGui/README.md)

## Build from source

Use Windows, Python 3.13, and the .NET 10 SDK. The installer build also uses Inno Setup. See the guide for packaging and signing instructions. The smoke test runs with simulated telemetry. [Standalone app build guide](src/Mechrevo14x.CurveGui/README.md) · [Release dependency versions and source](installer/RUNTIME-SOURCES.md)

```powershell
python -m pip install -r src/Mechrevo14x.CurveGui/requirements.txt pyinstaller==6.18.0
python tests/curve-gui-smoke.py
.\build-curve-gui.ps1
```

## Manual fan boost

With AC connected, the OEM Balanced profile active, and the OEM services running, restore the stock curve and click **Turn on boost**. Click **Turn off boost** to return control to the EC. On EC 2.12 the app begins shutting boost off after about seven seconds. The app also closes boost and restores factory automatic control if SPL, sPPT, or fPPT deviates. It sends no power-limit writes, preserves thermal protection, and never enables boost at sign-in.

EC 2.12 boost was validated in one **7.18-second** hardware trial on the target laptop. The two fans reached **5,875 / 5,940 RPM**, and all 25 active samples read **45 / 45 / 50 W**. The test confirmed factory control returned after boost was cleared. A simulated power deviation verified the UI response. [Release notes](RELEASE.md) · [Hardware validation](hardware-validation-plan.md)

## Companion battery tool

To set a battery charge limit on the Wujie 14X AMD with EC 2.12, see [Wujie 14X Battery Control](https://github.com/lronkitty/wujie14x-battery-control). It provides a standalone Windows GUI and CLI for checking charging status and setting a charge limit.

## Dependencies and research credits

### Projects used by the application or its build

- **LibreHardwareMonitorLib 0.9.6** supplies Ryzen SMU telemetry and the signed module. The module uses the installed **PawnIO** driver. [LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) · [PawnIO](https://pawnio.eu/)
- **PyQt6** provides the GUI, **PyInstaller** packages the application, and **Inno Setup** builds the Windows installer. [PyQt6](https://riverbankcomputing.com/software/pyqt/) · [PyInstaller](https://pyinstaller.org/) · [Inno Setup](https://jrsoftware.org/inno-setup)

### Windows EC interface

The OEM `UWACPIDriver.sys` installed with Mechrevo Control Center exposes the `ACPIDriver` device and its EC read/write requests. On July 8, 2026, minortex published an early Python implementation of this interface in `mech-forza-control` and later documented the Control Center call chain. The fan project’s own MIT-licensed C# `OemEc` wrapper calls the OEM interface to access EC temperature, fan RPM, and curve tables. [Early Windows implementation](https://github.com/minortex/mech-forza-control/blob/98e29c5131eeb9cd834419739e6596548ed23b82/tools/ec_rw.py) · [OEM call chain](https://github.com/minortex/mech-forza-control/blob/2b39842de4199ea0d809bed37e240ddcac82cc43/docs/llm/ec-setting-controls.md#L52-L62) · [C# wrapper](src/Mechrevo14x.CurveControl/Hardware.cs#L154)

### References used for implementation and validation

- **w568w's Wujie 14XA reverse-engineering notes** document the same model's OEM control center and ACPI/EC calls. **mech-forza-control** was used to cross-check the 16-step table format, Custom mode, and boost behavior. [Wujie 14XA reverse engineering](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) · [mech-forza-control](https://github.com/minortex/mech-forza-control)
- **RyzenAdj** provided the Hawk Point MP1 mailbox, power commands, and SMU field reference. **ec_reverse** helped explain how activating an EC curve can affect firmware power limits. [RyzenAdj](https://github.com/FlyGoat/RyzenAdj) · [ec_reverse](https://github.com/minortex/ec_reverse)
- **wujie14X-Linux-Driver** provided Linux hardware and OEM behavior notes for cross-checking the model. [wujie14X-Linux-Driver](https://github.com/LongSang01/wujie14X-Linux-Driver)

[Project license](LICENSE) · [Third-party notices](THIRD-PARTY-NOTICES.md) · [Installer runtime sources and licenses](installer/RUNTIME-SOURCES.md)
