# Repository guidance

- This repository contains the standalone WUJIE14XA Windows fan-curve application. The GUI also offers a manually switched OEM boost session. Keep the hardware detection checks when changing the backend.
- Use mock or read-only tests during development. Get explicit approval before writing to the EC or SMU, changing the OEM power profile, stopping an OEM service, or altering Windows security settings.
- Use `python tests/curve-gui-smoke.py` for the PyQt6 GUI tests. Use `build-curve-gui.ps1` for a local bundle. Simulator tests must never open a hardware handle.
- Keep assumptions about firmware behavior distinct from device measurements. Record mode, power-limit, and recovery observations in `hardware-validation-plan.md`.
- Keep OEM files, proprietary dependencies, research captures, logs, and private signing material out of Git. Release assets should come from verified builds with SHA-256 checksums. When publishing a GUI installer, keep `installer/RUNTIME-SOURCES.md` and the license notices in sync with the bundled versions.
