# Wujie 14X Fan Curves v1.0.1

独立 Windows 风扇曲线工具，适用于机械革命无界 14X AMD Ryzen 7 8845HS（WUJIE14XA、EC 1.32）。实际硬件控制依赖本机已有的机械革命 OEM 驱动和 PawnIO。可以使用 `--simulate` 在没有这些驱动的情况下试用界面。

- 最小化后每 10 秒刷新一次温度和转速。悬停通知区域图标时可查看最近一帧的温度和两路 RPM。恢复窗口后立即刷新，随后每秒更新。
- 支持在应用后继续编辑和重新应用。重新应用前会恢复并核对原厂控制。后台的功耗和温控检查保持原频率。
- 下载并解压 `Wujie14X-FanCurves-1.0.1-windows-x64.zip`，双击 `Install-SigningCertificate.bat`，也可使用同目录的 `.ps1`。脚本先验证文件，在授权信任自签证书之后打开安装向导。SmartScreen 仍可能要求确认。安装后从开始菜单打开 **Wujie 14X Fan Curves**。

已通过 GUI 模拟测试和打包启动验证。新版重新应用流程未在实机下发曲线。附带的 `Runtime-License-Notices.zip` 含运行库许可文本，安装 ZIP 的 SHA-256 见 `Release-SHA256SUMS.txt`。 [仓库源码](https://github.com/lronkitty/wujie14x-fan-curves/tree/v1.0.1) · [运行库对应源码](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.0.1/installer/RUNTIME-SOURCES.md)
