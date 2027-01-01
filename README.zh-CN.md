# Wujie 14X Fan Curves

[English](README.md) · **简体中文**

适用于机械革命无界 14X AMD Ryzen 7 8845HS（WUJIE14XA）的 Windows 风扇工具。

从 GitHub Releases 下载独立图形版的 Windows x64 安装 ZIP。解压全部文件后，双击 `Install-SigningCertificate.bat`，按提示确认是否信任当前用户的自签证书。脚本会校验文件，并在确认信任后打开安装向导。安装后从开始菜单打开 **Wujie 14X Fan Curves**。[下载最新版本](https://github.com/lronkitty/wujie14x-fan-curves/releases/latest)

没有草稿时，编辑器默认载入 **Super Aggressive（超积极散热）**。两路停转阈值为 30°C，35°C 起转（主风扇 30%，第二风扇 29%），56°C 请求 100%。编辑内容自动保存到 `current`。选择预设不会下发曲线，登录恢复仍使用上次成功应用的曲线。

## 独立图形版

- 在图上编辑两张 16 档 EC 曲线，支持回滞、停转阈值和自定义预设。同一会话可直接重新应用，恢复时使用第一次应用前保存的原厂表。
- 显示 EC 温度、两路转速及 AMD SMU 功耗限制。最小化后每 10 秒刷新，悬停通知区域图标可查看温度和两路转速。
- 首次启动跟随 Windows 显示语言，之后沿用已保存的语言。

## 固件兼容性

程序启动时自动识别机器型号、主板、BIOS 和 EC 版本，为 WUJIE14XA、WUJIE14-GX4HRXL 主板选择匹配的固件配置。未知组合会在访问硬件前被拦截。

| BIOS | EC | 可用功能 |
| --- | --- | --- |
| `N.1.13MRO14` | `1.32` | 原有曲线控制和一键强冷，需要插电。 |
| `N.1.14MRO50` | `2.12` | 支持曲线控制和短时一键强冷，持续检查实际功耗限制，发现偏离会自动撤回。 |

**EC 2.12 登录恢复（v1.1.6）**　插电且处于平衡档时，程序会在写回前核对完整的 96 字节曲线表。除两种待机状态外，还能识别本机观测到的原厂表和一种与旧版恢复行为吻合的混合表。确认 EC 已退出自定义控制且状态与功耗检查通过后，程序会归档过期记录，保留当前表。启用登录恢复时，程序随后可应用上次成功使用的曲线。若恢复中止，请保留记录并查看「设置 → 打开执行日志」。混合表恢复仅通过模拟测试。

应用曲线需要管理员权限、已安装的 OEM 驱动及 PawnIO，并且电脑需处于平衡档、关闭强冷且保持 OEM 服务运行。EC 2.12 只读取 SPL／sPPT／fPPT，保留温控保护，并使用本机 2.12 的现场快照恢复原厂自动调速。升级到 EC 2.12 后，需先手动成功应用一次才能在登录时自动应用该版本的曲线。「设置 → 打开执行日志」可查看启动、应用和恢复结果。

独立探针已在目标机器验证 EC 2.12 的短时曲线接管和原厂恢复。插电试验期间，SPL／sPPT／fPPT 保持在 45／45／50 W。正式安装版已通过实机只读检查和模拟验证。[发布说明](RELEASE.md) · [图形版使用和构建说明](src/Mechrevo14x.CurveGui/README.md) · [实机验证范围](hardware-validation-plan.md)

## 一键强冷

插电、处于原厂平衡档且 OEM 服务运行时，先恢复原厂曲线，再点击 **开启强冷**。点击 **关闭强冷** 可提前交还原厂自动调速。EC 2.12 约七秒后会自动开始关闭强冷。检测到 SPL／sPPT／fPPT 偏离时也会关闭并恢复原厂调速。强冷流程不写功耗、不切档，保留温控保护，登录时不会自动开启强冷。

EC 2.12 强冷只做过一次 **7.18 秒**的实机短测。两路达到 **5875／5940 RPM**，开启期间 25 次采样均为 **45／45／50 W**，关闭后确认恢复原厂自动调速。功耗偏离后的界面反馈通过模拟测试。[发布说明](RELEASE.md) · [实机验证记录](hardware-validation-plan.md)

## 电池充电上限工具

如果也想设置无界 14X AMD（EC 2.12）的电池充电上限，推荐使用独立项目 [Wujie 14X Battery Control](https://github.com/lronkitty/wujie14x-battery-control)。它提供 Windows 图形界面和命令行，可查看充电状态并设置充电上限。

## 依赖与技术来源

### 实际使用的项目

- **LibreHardwareMonitorLib 0.9.6** 提供图形版后台使用的 Ryzen SMU 遥测实现和签名模块。**PawnIO** 是该模块在 Windows 上使用的硬件访问驱动。[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) · [PawnIO](https://pawnio.eu/)
- **PyQt6** 提供图形界面，**PyInstaller** 打包应用，**Inno Setup** 生成 Windows 安装程序。[PyQt6](https://riverbankcomputing.com/software/pyqt/) · [PyInstaller](https://pyinstaller.org/) · [Inno Setup](https://jrsoftware.org/inno-setup)

### Windows EC 接口来源

机械革命官方控制中心安装的 `UWACPIDriver.sys` 提供 `ACPIDriver` 设备及其 EC 读写接口。minortex 于 2026 年 7 月 8 日在 `mech-forza-control` 中公开了调用同一接口的早期 Python 实现，后来还记录了官方控制中心的调用链。本项目自行实现的 C# `OemEc` 封装采用 MIT 许可，通过原厂接口访问 EC 温度、风扇转速及曲线表。 [早期 Windows 实现](https://github.com/minortex/mech-forza-control/blob/98e29c5131eeb9cd834419739e6596548ed23b82/tools/ec_rw.py) · [原厂调用链](https://github.com/minortex/mech-forza-control/blob/2b39842de4199ea0d809bed37e240ddcac82cc43/docs/llm/ec-setting-controls.md#L52-L62) · [C# 封装](src/Mechrevo14x.CurveControl/Hardware.cs#L154)

### 实现与验证中采用的资料

- **w568w 的 Wujie 14XA 逆向记录**提供同机型 OEM 控制中心及 ACPI／EC 调用的主要参考。**mech-forza-control** 用于交叉核对 16 档曲线格式、Custom 模式及强冷行为。[同机型逆向记录](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) · [mech-forza-control](https://github.com/minortex/mech-forza-control)
- **RyzenAdj** 提供 Hawk Point MP1 邮箱、功耗指令及 SMU 字段参考。**ec_reverse** 用于核对接管风扇曲线可能触发的固件功耗仲裁。[RyzenAdj](https://github.com/FlyGoat/RyzenAdj) · [ec_reverse](https://github.com/minortex/ec_reverse)
- **wujie14X-Linux-Driver** 提供同系列 Linux 硬件和 OEM 行为记录，用于交叉核对。[wujie14X-Linux-Driver](https://github.com/LongSang01/wujie14X-Linux-Driver)

[许可证](LICENSE) · [第三方许可证及参考](THIRD-PARTY-NOTICES.md) · [安装包运行库及源码](installer/RUNTIME-SOURCES.md)
