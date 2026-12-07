# 第三方许可证及参考

本项目自有代码使用 MIT。发行 DLL 仅包含本项目代码，引用用户已有的 Fan Control 插件 API。开发下载、参考源码、Gist、驱动、签名包、第三方 DLL 及测试运行时均不随插件发行。

独立曲线编辑器的安装包另含运行库。随 PyQt6 分发的 GUI 整体采用 GPL v3，本项目自有源码也可按 MIT 许可单独使用。Qt 和其他运行库保留各自的上游许可。项目含 GUI 和安装程序源码，可自行构建。[安装包运行库、许可和源码](installer/RUNTIME-SOURCES.md)

| 项目 | 用途 | 许可与来源 |
|---|---|---|
| Rem0o Fan Control V287 / FanControl.Plugins | 引用官方 API 组建与验证宿主接口。编译时取自上游发行包 | 保留上游发行条款。插件不分发该 DLL。 [V287](https://github.com/Rem0o/FanControl.Releases/releases/tag/V287) · [插件 API](https://github.com/Rem0o/FanControl.Releases/wiki/Plugins) |
| FanControl.DellPlugin 与 FanControl.LenovoPlugin | 文档与传感器注册、日志注入参考。没有复制源代码 | [DellPlugin](https://github.com/Rem0o/FanControl.DellPlugin) · [LenovoPlugin MIT](https://github.com/jiarandiana0307/FanControl.LenovoPlugin/blob/master/LICENSE.txt) |
| w568w Gist | 同机型的 ACPI 调用、版本对比及硬件时序证据 | 原文保留作者权利。完整副本保存在 Git 忽略的本地研究目录。 [Gist](https://gist.github.com/w568w/b2fc5f9d1f4dff13efe751abec27b396) |
| mech-forza-control 与 wujie14X-Linux-Driver | 交叉核对同机型地址、曲线与功耗档位行为。没有纳入源码或驱动 | [mech-forza GPL-3.0](https://github.com/minortex/mech-forza-control/blob/master/LICENSE) · [LongSang01](https://github.com/LongSang01/wujie14X-Linux-Driver) |
| MECHREVO 控制中心和 UWACPIDriver | 静态分析 OEM 包并在运行时使用本机已有的驱动 | 不随本项目重新分发。 [机械革命下载页](https://www.mechrevo.com/cn/downloads) |
| xUnit / Microsoft.NET.Test.Sdk / ReferenceAssemblies | 开发、编译和测试环境 | 仅作为开发依赖。 [xUnit Apache-2.0](https://github.com/xunit/xunit/blob/v2/main/license.txt) · [Microsoft.NET.Test.Sdk MIT](https://github.com/microsoft/vstest/blob/main/LICENSE) · [.NET Framework 引用程序集包](https://www.nuget.org/packages/Microsoft.NETFramework.ReferenceAssemblies/1.0.3) |
| ILSpy、iced-x86 | 本地反编译和反汇编 | 开发参考工具。 [ILSpy MIT](https://github.com/icsharpcode/ILSpy/blob/master/LICENSE.txt) · [iced-x86 MIT](https://github.com/icedland/iced/blob/master/LICENSE.txt) |
