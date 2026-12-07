# Wujie 14X Fan Curves v1.0.2

## English

- Removed automatic cycling between OEM boost and normal fan control, along with the legacy Fan Control plugin and standalone boost command.
- Added a manual boost button to the curve editor. Restore the stock curve before turning on boost.
- Boost monitors the original SPL, sPPT, and fPPT. If a limit deviates from the baseline, the app automatically initiates boost shutdown and rechecks power. The boost flow does not write CPU power limits or reapply the OEM Balanced profile.

The GUI simulation and packaged startup passed. **Actual power behavior during boost has yet to be verified on the target hardware.** Extract the Windows x64 installation ZIP and run `Install-SigningCertificate.bat` or the accompanying PowerShell script to verify the files and open Setup.

## 简体中文

- 移除了在强冷和原厂自动调速之间反复切换的功能，同时移除了旧插件和独立强冷命令。
- 曲线界面新增 **一键强冷**。开启前需要恢复原厂曲线。
- 开启前记录 SPL／sPPT／fPPT。运行中一旦检测到功耗限制偏离基线，程序会自动关闭强冷并复核功耗。强冷流程不写入 CPU 功耗限制，也不重新切换平衡档。

已通过 GUI 模拟测试和打包启动验证。**强冷期间的实际功耗仍未在本机验证。** 解压 Windows x64 安装 ZIP 后，运行 `Install-SigningCertificate.bat` 或同目录的 PowerShell 脚本，即可校验文件并打开安装向导。

[Source code / 源码](https://github.com/lronkitty/wujie14x-fan-curves/tree/v1.0.2) · [Runtime source and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.0.2/installer/RUNTIME-SOURCES.md)
