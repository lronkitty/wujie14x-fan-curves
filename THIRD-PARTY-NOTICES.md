# 第三方许可证及参考

本项目自有代码使用 MIT。OEM 驱动和本地逆向资料由各自来源提供。

独立曲线编辑器的安装包另含运行库。随 PyQt6 分发的 GUI 整体采用 GPL v3，本项目自有源码也可按 MIT 许可单独使用。Qt 和其他运行库保留各自的上游许可。项目含 GUI 和安装程序源码，可自行构建。[安装包运行库、许可和源码](installer/RUNTIME-SOURCES.md)

## Windows EC interface provenance · Windows EC 接口来源

- **OEM driver / 原厂驱动** — The Mechrevo Control Center driver, `UWACPIDriver.sys`, exposes the Windows `ACPIDriver` device and EC read/write requests. The tool uses the driver already installed on the machine. 机械革命控制中心配套的原厂驱动提供设备和 EC 读写接口，本项目运行时使用机器上已有的驱动。 [原厂调用链分析 / OEM call chain](https://github.com/minortex/mech-forza-control/blob/2b39842de4199ea0d809bed37e240ddcac82cc43/docs/llm/ec-setting-controls.md#L52-L62)
- **minortex** — The July 8, 2026 commit of `mech-forza-control` contains an early public Python implementation for the same OEM interface. This project used it as a research reference. minortex 在 2026 年 7 月 8 日公开了调用同一原厂接口的早期 Python 实现，本项目用它作技术参考。 [早期 Windows 实现 / Early Windows implementation](https://github.com/minortex/mech-forza-control/blob/98e29c5131eeb9cd834419739e6596548ed23b82/tools/ec_rw.py)
- **C# wrapper / C# 封装** — This project implements its own `OemEc` wrapper in C# under the repository’s MIT license. The wrapper calls the OEM interface. 本项目的 `OemEc` 是自行实现的 C# 封装，通过原厂接口读写 EC，适用本仓库的 MIT 许可。 [C# 源码 / C# source](src/Mechrevo14x.CurveControl/Hardware.cs#L154) · [MIT 许可 / MIT license](LICENSE)

## Other references · 其他参考

| 项目 | 用途 | 许可与来源 |
|---|---|---|
| w568w Gist | 同机型的 ACPI 调用、版本对比及硬件时序证据 | 原文保留作者权利。完整副本保存在 Git 忽略的本地研究目录。 [Gist](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) |
| mech-forza-control 与 wujie14X-Linux-Driver | 交叉核对同机型地址、曲线与功耗档位行为。没有纳入源码或驱动 | [mech-forza GPL-3.0](https://github.com/minortex/mech-forza-control/blob/master/LICENSE) · [LongSang01](https://github.com/LongSang01/wujie14X-Linux-Driver) |
| MECHREVO 控制中心和 UWACPIDriver | 静态分析 OEM 包并在运行时使用本机已有的驱动 | 不随本项目重新分发。 [机械革命下载页](https://www.mechrevo.com/cn/downloads) |
| ILSpy、iced-x86 | 本地反编译和反汇编 | 开发参考工具。 [ILSpy MIT](https://github.com/icsharpcode/ILSpy/blob/master/LICENSE.txt) · [iced-x86 MIT](https://github.com/icedland/iced/blob/master/LICENSE.txt) |
