# Wujie 14X Fan Curves v1.0.6

## English

- Automatically selects the firmware profile for BIOS `N.1.13MRO14` / EC `1.32` or BIOS `N.1.14MRO50` / EC `2.12` on the supported WUJIE14XA. Unknown combinations are blocked before hardware access.
- EC 2.12 curve control keeps the OEM Balanced profile and thermal protections in place, leaves OEM services running, and does not write CPU power limits or enable boost. A deviation in SPL, sPPT, or fPPT automatically triggers rollback using the same machine’s EC 2.12 snapshot.
- The per-user elevated login task checks recovery before applying the last successfully saved curve for the detected firmware. Open **Settings → Open execution log** to see each step.

A standalone probe validated short curve activation and factory restoration on EC 2.12 hardware. On AC, the power limits stayed at **45 / 45 / 50 W** throughout the trial. **The release build was verified through read-only hardware checks and simulation. Live EC writes were tested with the probe only.**

Extract the entire Windows x64 ZIP and run `Install-SigningCertificate.bat` or the accompanying PowerShell script. The script verifies the files and prompts before trusting the certificate and opening Setup.

## 简体中文

- 自动识别支持的无界 14X 固件组合，分别加载 BIOS `N.1.13MRO14`／EC `1.32` 和 BIOS `N.1.14MRO50`／EC `2.12` 的配置。未知组合在访问硬件前拦截。
- EC 2.12 曲线控制保持平衡档和温控保护，官方服务继续运行。全程只读核对 CPU 功耗限制，强冷保持关闭。检测到 SPL／sPPT／fPPT 偏离时，自动用本机 2.12 的现场快照撤回并恢复原厂自动调速。
- 当前用户的管理员登录任务先核验恢复结果，再应用对应固件上次成功保存的曲线。「设置 → 打开执行日志」可查看各阶段结果。

EC 2.12 的短时曲线接管和原厂恢复已由独立探针实机验证。插电期间，三项功耗限制全程保持 **45／45／50 W**。**正式安装版只做了实机只读和模拟验证，实机写入仅由独立探针执行。**

解压整个 Windows x64 安装 ZIP，运行 `Install-SigningCertificate.bat` 或附带的 PowerShell 脚本。脚本校验文件，确认信任证书后打开安装程序。

ZIP SHA-256: `915944576d7a8a8bef09369c1ffbbc2ea72058b04fb1d4cea14dcc6bc4275ebd`

[Hardware validation / 实机验证记录](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.0.6/hardware-validation-plan.md) · [Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.0.6/installer/RUNTIME-SOURCES.md)

---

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
