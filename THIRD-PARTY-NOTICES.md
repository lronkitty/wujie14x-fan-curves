# 第三方许可证及参考

本项目自有代码使用 MIT。OEM 驱动和本地逆向资料由各自来源提供。

独立曲线编辑器的安装包另含运行库。随 PyQt6 分发的 GUI 整体采用 GPL v3，本项目自有源码也可按 MIT 许可单独使用。Qt 和其他运行库保留各自的上游许可。项目含 GUI 和安装程序源码，可自行构建。[安装包运行库、许可和源码](installer/RUNTIME-SOURCES.md)

| 项目 | 用途 | 许可与来源 |
|---|---|---|
| w568w Gist | 同机型的 ACPI 调用、版本对比及硬件时序证据 | 原文保留作者权利。完整副本保存在 Git 忽略的本地研究目录。 [Gist](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) |
| mech-forza-control 与 wujie14X-Linux-Driver | 交叉核对同机型地址、曲线与功耗档位行为。没有纳入源码或驱动 | [mech-forza GPL-3.0](https://github.com/minortex/mech-forza-control/blob/master/LICENSE) · [LongSang01](https://github.com/LongSang01/wujie14X-Linux-Driver) |
| MECHREVO 控制中心和 UWACPIDriver | 静态分析 OEM 包并在运行时使用本机已有的驱动 | 不随本项目重新分发。 [机械革命下载页](https://www.mechrevo.com/cn/downloads) |
| ILSpy、iced-x86 | 本地反编译和反汇编 | 开发参考工具。 [ILSpy MIT](https://github.com/icsharpcode/ILSpy/blob/master/LICENSE.txt) · [iced-x86 MIT](https://github.com/icedland/iced/blob/master/LICENSE.txt) |
