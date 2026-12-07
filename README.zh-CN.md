# Wujie 14X Fan Curves

[English](README.md) · **简体中文**

适用于机械革命无界 14X AMD Ryzen 7 8845HS（WUJIE14XA）的 Windows 风扇工具。

| 工具 | 功能 |
|---|---|
| `FanControl.Mechrevo14x.dll` | Rem0o Fan Control V287 x64（.NET Framework 4.8）插件。提供两路 RPM 与共用的强冷占空比控制器。 |
| `Mechrevo14x.Boost.exe` | 独立强冷命令。支持查询、开启、关闭和切换。 |
| [Wujie 14X Fan Curves](src/Mechrevo14x.CurveGui/README.md) | 独立图形曲线编辑器。支持两张 16 档表、预设、应用后编辑和重新应用。源码可本地构建，`--simulate` 可在不连接硬件的情况下试用。 |

从 GitHub Releases 下载独立图形版的 Windows x64 安装 ZIP。解压全部文件后，双击 `Install-SigningCertificate.bat`，按提示确认是否信任当前用户的自签证书。脚本会校验文件，并在确认信任后打开安装向导。安装后从开始菜单打开 **Wujie 14X Fan Curves**。[下载 v1.0.1](https://github.com/lronkitty/wujie14x-fan-curves/releases/tag/v1.0.1)

图形版可独立运行，无需安装 Rem0o Fan Control。插件和强冷命令可从源码单独构建。[发布说明](RELEASE.md) · [第三方许可证及参考](THIRD-PARTY-NOTICES.md) · [安装包运行库及源码](installer/RUNTIME-SOURCES.md)

## 独立图形版

- 在图上编辑两张 16 档 EC 曲线，支持回滞、停转阈值、自定义预设和重新应用。
- 显示 EC 温度、两路转速及 AMD SMU 功耗限制。最小化后每 10 秒刷新，悬停通知区域图标可查看温度和两路转速。
- 实机验证配置为 WUJIE14XA、WUJIE14-GX4HRXL 主板、BIOS `N.1.13MRO14` 和 EC `1.32`。应用曲线需要管理员权限、已安装的 OEM 驱动及 PawnIO，并且电脑需插电、处于平衡档、关闭强冷且保持 OEM 服务运行。

[图形版使用和构建说明](src/Mechrevo14x.CurveGui/README.md) · [实机验证范围](hardware-validation-plan.md)

## 插件支持状态

| 功能 | 状态 |
|---|---|
| 自动识别 WUJIE14XA、GX4HRXL 主板及 8845HS | 已实现。通过本机只读盘点核对识别输入，并通过 Mock 测试识别逻辑 |
| 主风扇、第二风扇 RPM 传感器 | 已实现、已编译、已通过 Mock 测试。用户已在本机 V287 加载并看到两路读数。第二通道的准确性与物理对应关系待核对 |
| Fan Control 百分比控制和原生曲线 | 已实现双风扇共用一个控制器，百分比表示强冷开启时间占比。连续控制尚未进行实机验证 |
| 原厂自动控制、CPU 功耗档位、温度保护 | 只切换已单次实机验证的强冷位。关闭时交回 EC 自动控制，不重新应用平衡模式。完整原厂曲线、有效功耗限制及连续控制仍待实机验证 |
| 与 GCUService 共存 | 保留官方服务与驱动，检测到档位或强冷状态被其他软件更改时暂停控制 |

## 读取路径

插件用 Fan Control 的 `IPlugin2` 和 `FanSensors` 注册两个 RPM 传感器。仅在系统厂商、机型、主板、CPU 匹配且已安装的 OEM 驱动与静态核对的 .58 V3 样本哈希一致时启用后端。它复用 `UWACPIDriver.sys`，通过 Windows 的 `ACPIDriver` 设备读取四个固定转速字节。第二风扇的低字节地址小于高字节地址。每次读高、低、高，跨字节进位不一致时重试一次。读不到的转速显示为不可用，成功读取的零值显示为 0 RPM。

设备接口要求以含写访问权的句柄发送 OEM 的读 IOCTL，驱动把该 IOCTL 分派给 ACPI `ECRR`。RPM 读取与强冷控制各有入口，插件启动、加载及转速采样不会写入 EC。强冷写入复用独立命令的固定 OEM 接口。参阅[硬件验证计划](hardware-validation-plan.md)中的协议证据。

## 强冷占空比控制

- 在 `Controls` 中启用「无界 14X 双风扇强冷占空比」，可选择 Fan Control 的手动百分比或原生温控曲线。0% 交回 EC 自动控制，100% 持续强冷。50% 在稳定输入下约为 6 秒强冷和 6 秒自动交替。百分比表示时间占比，实际 RPM 由风扇响应和 EC 自动策略决定。
- 算法按 6 秒时隙累计请求百分比以分配强冷脉冲。相邻需求相同的时隙合并，只在强冷状态发生变化时写入。低占比会拉长两次强冷之间的自动间隔。0%、停用控制及正常关闭会立即尝试清除由插件开启的强冷。
- 设备档位或强冷状态被外部改变、通信失败或恢复长时间中断的更新时，插件暂停控制并在可以执行时清理。插件进程被强制结束时无法执行清理，可通过独立命令的 `off` 检查并清除强冷。建议跳过风扇转速校准，因为校准假定百分比与稳定转速对应。

## 构建和 Mock 测试

在 Windows 上准备 .NET 10 SDK 和 Fan Control V287 **`.NET Framework 4.8`** 发行包中的 `FanControl.Plugins.dll`。已有默认安装时直接运行：

~~~powershell
.\build.ps1
~~~

也可显式提供 SDK 和 API 位置：

~~~powershell
.\build.ps1 -Dotnet 'C:\path\dotnet.exe' -FanControlApiDll 'C:\path\FanControl.Plugins.dll'
~~~

脚本编译 Release x64、运行 xUnit Mock 测试，并输出 `artifacts/FanControl.Mechrevo14x.dll`。Mock 测试使用注入的后端，测试中不会打开设备。CI 同样下载固定版本的 API 并核验归档与 DLL，构建产物只包含插件 DLL。Fan Control 的 .NET 10 发行版尚未做兼容验证。 [Fan Control V287](https://github.com/Rem0o/FanControl.Releases/releases/tag/V287) · [官方插件 API](https://github.com/Rem0o/FanControl.Releases/wiki/Plugins)

## 硬件验证入口

### 独立强冷命令

`artifacts/Mechrevo14x.Boost.exe` 可独立运行，无需加载 Fan Control 插件。从项目目录执行：

~~~powershell
.\artifacts\Mechrevo14x.Boost.exe        # 切换
.\artifacts\Mechrevo14x.Boost.exe status # 只读状态和两路 RPM
.\artifacts\Mechrevo14x.Boost.exe on     # 开启
.\artifacts\Mechrevo14x.Boost.exe off    # 关闭
~~~

无参数等于 `toggle`。强冷保持到手动关掉或 EC／官方服务覆盖。关闭只清除强冷位并读回确认；命令不发送平衡模式或其他档位指令。写入范围限于本机验证过的 WUJIE14XA、BIOS `N.1.13MRO14`、EC `1.32` 和已核对哈希的 OEM 驱动。只读状态可用于判断当前开关，退出码 1 表示执行或状态验证失败，2 表示参数错误。独立构建命令为 `.\build-boost.ps1`，不依赖 Fan Control API。

### Fan Control RPM 插件

把 DLL 放到 Fan Control 的 `Plugins` 文件夹。先查看两路 RPM，再按[硬件验证计划](hardware-validation-plan.md)验证控制器。插件不要求启动辅助程序或关闭官方服务。

如果 V287 的 Home 首页没有转速卡片，先打开刷新按钮右侧的布局菜单，取消勾选 **Hide fan speed cards**，再到 **Speeds** 区域找“无界 14X 主风扇”和“无界 14X 第二风扇”。如果单个卡片仍被隐藏，可开启 **Show hidden cards**。也可以在 **Settings → Sensors** 检查插件是否出现在传感器来源中。控制器只在验证过的 BIOS `N.1.13MRO14` 和 EC `1.32` 上注册。

## 依赖与技术来源

### 实际使用的项目

- **LibreHardwareMonitorLib 0.9.6** 提供图形版后台使用的 Ryzen SMU 遥测实现和签名模块。**PawnIO** 是该模块在 Windows 上使用的硬件访问驱动。EC 温度、转速和曲线访问使用本机已安装的机械革命 OEM 驱动。[LibreHardwareMonitor](https://github.com/LibreHardwareMonitor/LibreHardwareMonitor) · [PawnIO](https://pawnio.eu/)
- **PyQt6** 提供图形界面，**PyInstaller** 打包应用，**Inno Setup** 生成 Windows 安装程序。[PyQt6](https://riverbankcomputing.com/software/pyqt/) · [PyInstaller](https://pyinstaller.org/) · [Inno Setup](https://jrsoftware.org/inno-setup)
- **Rem0o Fan Control Plugin API** 用于仓库中的可选 RPM／强冷插件。[插件 API](https://github.com/Rem0o/FanControl.Releases/wiki/Plugins)

### 实现与验证中采用的资料

- **w568w 的 Wujie 14XA 逆向记录**提供同机型 OEM 控制中心及 ACPI／EC 调用的主要参考。**mech-forza-control** 用于交叉核对 16 档曲线格式、Custom 模式及强冷行为。[同机型逆向记录](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) · [mech-forza-control](https://github.com/minortex/mech-forza-control)
- **RyzenAdj** 提供 Hawk Point MP1 邮箱、功耗指令及 SMU 字段参考。**ec_reverse** 用于核对接管风扇曲线可能触发的固件功耗仲裁。[RyzenAdj](https://github.com/FlyGoat/RyzenAdj) · [ec_reverse](https://github.com/minortex/ec_reverse)
- **wujie14X-Linux-Driver** 提供同系列 Linux 硬件和 OEM 行为记录，用于交叉核对。[wujie14X-Linux-Driver](https://github.com/LongSang01/wujie14X-Linux-Driver)

[许可证](LICENSE) · [第三方许可证及参考](THIRD-PARTY-NOTICES.md) · [安装包运行库及源码](installer/RUNTIME-SOURCES.md)
