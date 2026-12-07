# Wujie 14X Fan Curves

[English](README.md) · **简体中文**

适用于机械革命无界 14X AMD Ryzen 7 8845HS（WUJIE14XA）的 Windows 风扇工具。

从 GitHub Releases 下载独立图形版的 Windows x64 安装 ZIP。解压全部文件后，双击 `Install-SigningCertificate.bat`，按提示确认是否信任当前用户的自签证书。脚本会校验文件，并在确认信任后打开安装向导。安装后从开始菜单打开 **Wujie 14X Fan Curves**。[下载最新版本](https://github.com/lronkitty/wujie14x-fan-curves/releases/latest)

## 独立图形版

- 在图上编辑两张 16 档 EC 曲线，支持回滞、停转阈值、自定义预设和重新应用。
- 显示 EC 温度、两路转速及 AMD SMU 功耗限制。最小化后每 10 秒刷新，悬停通知区域图标可查看温度和两路转速。
- 实机验证配置为 WUJIE14XA、WUJIE14-GX4HRXL 主板、BIOS `N.1.13MRO14` 和 EC `1.32`。应用曲线需要管理员权限、已安装的 OEM 驱动及 PawnIO，并且电脑需插电、处于平衡档、关闭强冷且保持 OEM 服务运行。

[图形版使用和构建说明](src/Mechrevo14x.CurveGui/README.md) · [实机验证范围](hardware-validation-plan.md)

## 一键强冷

点击 **开启强冷** 进入独立的 OEM 强冷会话，点击 **关闭强冷** 交还原厂自动调速。应用曲线和开启强冷需要分开进行。强冷只切换 OEM 强冷位，并持续核对开启前的 SPL／sPPT／fPPT。功耗偏离、档位或保护状态发生变化时，程序会尝试关闭强冷。

## 依赖与技术来源

### 实际使用的项目

- **LibreHardwareMonitorLib 0.9.6** 提供图形版后台使用的 Ryzen SMU 遥测实现和签名模块。**PawnIO** 是该模块在 Windows 上使用的硬件访问驱动。EC 温度、转速和曲线访问使用本机已安装的机械革命 OEM 驱动。[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) · [PawnIO](https://pawnio.eu/)
- **PyQt6** 提供图形界面，**PyInstaller** 打包应用，**Inno Setup** 生成 Windows 安装程序。[PyQt6](https://riverbankcomputing.com/software/pyqt/) · [PyInstaller](https://pyinstaller.org/) · [Inno Setup](https://jrsoftware.org/inno-setup)

### 实现与验证中采用的资料

- **w568w 的 Wujie 14XA 逆向记录**提供同机型 OEM 控制中心及 ACPI／EC 调用的主要参考。**mech-forza-control** 用于交叉核对 16 档曲线格式、Custom 模式及强冷行为。[同机型逆向记录](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) · [mech-forza-control](https://github.com/minortex/mech-forza-control)
- **RyzenAdj** 提供 Hawk Point MP1 邮箱、功耗指令及 SMU 字段参考。**ec_reverse** 用于核对接管风扇曲线可能触发的固件功耗仲裁。[RyzenAdj](https://github.com/FlyGoat/RyzenAdj) · [ec_reverse](https://github.com/minortex/ec_reverse)
- **wujie14X-Linux-Driver** 提供同系列 Linux 硬件和 OEM 行为记录，用于交叉核对。[wujie14X-Linux-Driver](https://github.com/LongSang01/wujie14X-Linux-Driver)

[许可证](LICENSE) · [第三方许可证及参考](THIRD-PARTY-NOTICES.md) · [安装包运行库及源码](installer/RUNTIME-SOURCES.md)
