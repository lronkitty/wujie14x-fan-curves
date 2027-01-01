# Wujie 14X Fan Curves v1.1.6

## English

- Fixes a sign-in recovery loop on EC 2.12. The app checks the entire 96-byte table before rollback and recognizes the observed factory and mixed tables alongside both standby patterns.
- Once the inactive state and power limits are verified, the app archives stale records without replaying the previous table. Interrupted writes must match the expected write order. Unrecognized tables block recovery and retain the record for diagnosis.
- Mock tests covered login resume, manual Apply, interrupted writes, power drift and unknown tables. The mixed table was observed with read-only diagnostics. This build has not been tested through a real reboot or hardware writes.

## 简体中文

- 修复 EC 2.12 登录后反复提示恢复原厂的问题。回写前核对完整的 96 字节曲线表，支持此前两种待机状态、本机观测到的原厂表和特定混合表。
- 确认自定义控制已关闭且功耗检查通过后，归档过期记录，保留当前表。写入中断时会核对写入顺序，遇到未知表则停止恢复并保留记录。
- 登录恢复、手动应用、中断写入、功耗偏离和未知表保护均通过模拟测试。混合表来自本机只读观察，本版未进行真实重启或实机写入测试。

[Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.1.6/installer/RUNTIME-SOURCES.md)

# Wujie 14X Fan Curves v1.1.5

## English

- Fixes Apply after standby on EC 2.12 when all 96 curve-table bytes are zero. The earlier pattern with only offset 32 set to `0x02` remains supported. This recovery path requires AC power and the OEM Balanced profile.
- A single seven-second probe trial with Super Aggressive increased the two readings from 2,126 / 2,139 to 2,778 / 2,814 RPM. All 30 active samples showed 45 / 45 / 50 W limits. The probe restored the entire table and both control bits. It left power limits, thermal protection, OEM services and the performance profile unchanged.
- Both patterns passed mock tests, including interruption recovery and rollback on power drift. Hardware writes were tested with the probe only. The packaged app has not undergone a hardware write test.

## 简体中文

- 修复 EC 2.12 待机后曲线表全零时无法应用的问题。继续兼容仅偏移 32 处为 `0x02` 的表。这条恢复路径要求插电并保持原厂平衡档。
- 使用 Super Aggressive 进行了一次约 7 秒的独立探针实测。两路转速从 2126／2139 升至 2778／2814 RPM，30 组运行采样的功耗限制均为 45／45／50 W。测试后已核对 96 字节曲线表和两个控制位恢复原值。未写功耗、切档、开启强冷、停止官方服务或更改温控保护。
- 两种现场均通过模拟测试，覆盖中断恢复和功耗偏离撤回。硬件写入仅由独立探针验证，安装版未做实机写入测试。

[Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.1.5/installer/RUNTIME-SOURCES.md)

# Wujie 14X Fan Curves v1.1.2

## English

- **Super Aggressive** is the fourth built-in preset and the default for an empty editor. Both fans stop below 30°C, start at 35°C with 30% / 29% duty, and request 100% at 56°C. These are curve targets. Actual RPM depends on the EC.
- The editor saves changes as `current` before Apply. Existing drafts take priority. Sign-in resume still uses the last successfully applied curve. The execution log refreshes every second while open.
- On AC in Balanced mode, EC 2.12 can recognize the observed post-standby table, archive stale recovery records and temporarily enable AP fan management for curves. The original AP bit is restored on normal exit. No EC 2.12 power-limit writes are used.
- A seven-second probe showed both fans responding with limits at 45/45/50 W. Recovery and boost after standby were tested with mocks. The packaged build has not been hardware-tested.

## 简体中文

- 新增第四档内置预设 **Super Aggressive（超积极散热）**，没有草稿时默认载入。两路均以 30°C 为停转阈值，35°C 分别以 30% 和 29% 起转，56°C 请求 100%。实际转速由 EC 决定。
- 编辑内容自动保存到 `current`，已有草稿优先。登录恢复仍使用上次成功应用的曲线。内置执行日志打开时每秒刷新。
- 针对 EC 2.12 插电平衡档下已识别的待机现场，支持归档过期记录，应用曲线时按需开启 AP 风扇管理，正常退出时恢复使能位。EC 2.12 不写功耗限制。
- 独立探针约 7 秒实测确认两路风扇响应，功耗限制保持 45/45/50 W。待机恢复和待机后强冷通过模拟测试，安装版未进行实机写入验证。

[Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.1.2/installer/RUNTIME-SOURCES.md)

# Wujie 14X Fan Curves v1.1.1

## English

Use **Presets → Delete custom preset** to remove a preset you added. Only user-created presets can be deleted. The app asks for confirmation and keeps the curve currently being edited or applied.

## 简体中文

在 **预设 → 删除自定义预设** 中选择名称并确认，即可删除自己添加的预设。删除功能仅适用于用户自建预设，内置预设不可删除，当前编辑或已经应用的曲线不受影响。

[Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.1.1/installer/RUNTIME-SOURCES.md)

---

# Wujie 14X Fan Curves v1.1.0

## English

- Edit a curve after applying it and click **Apply curve** again in the same session. The app keeps the factory snapshot from before the first application for restoration.
- On EC 2.12, Apply clears an old recovery record if the current Custom flag and both tables already match the saved factory state.
- The README links to [Wujie 14X Battery Control](https://github.com/lronkitty/wujie14x-battery-control), a separate Windows charge-limit utility.

The update, interrupted-write recovery, and power-deviation rollback passed simulated tests.

## 简体中文

- 曲线应用后可以继续编辑，改完直接再点 **应用曲线**。程序保留首次应用前的原厂快照，供之后恢复。
- EC 2.12 应用前会核对实际接管位和两张表。确认已经恢复到原厂状态时，自动清理旧恢复记录。
- 中英文 README 加入独立项目 [Wujie 14X Battery Control](https://github.com/lronkitty/wujie14x-battery-control) 的推荐链接，用于设置电池充电上限。

重复应用、写入中断恢复和功耗偏离回退均通过模拟测试。

[Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.1.0/installer/RUNTIME-SOURCES.md)

---

# Wujie 14X Fan Curves v1.0.8

## English

On first launch, the app follows the Windows display-language preferences and uses the first supported language, Simplified Chinese or English. It falls back to English if there is no match. Later launches use the saved choice, including any manual change made in the language menu. Upgrades keep the existing language setting.

Extract the Windows x64 installer ZIP and run `Install-SigningCertificate.bat` or the accompanying PowerShell script to verify the files and open Setup.

## 简体中文

首次启动按 Windows 显示语言的优先顺序选择简体中文或英文，没有匹配时使用英文。之后启动读取已保存的语言，手动切换也会保存。已有语言设置在升级后继续生效。

解压 Windows x64 安装 ZIP，运行 `Install-SigningCertificate.bat` 或同目录的 PowerShell 脚本，即可校验文件并打开安装程序。

[Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.0.8/installer/RUNTIME-SOURCES.md)

---

# Wujie 14X Fan Curves v1.0.7

## English

- Adds one-click OEM fan boost for BIOS `N.1.14MRO50` / EC `2.12`. The app still detects the BIOS and EC versions automatically and keeps the existing EC 1.32 behavior.
- EC 2.12 boost requires AC power, the OEM Balanced profile, and running OEM services. After about seven seconds the app begins clearing boost. It also closes boost early when it detects a deviation in SPL, sPPT, or fPPT, then verifies that factory automatic fan control has resumed. It leaves the power limits, OEM services, and thermal protection in place.
- Hardware validation was limited to **one 7.18-second EC 2.12 boost trial**. The fans reached **5,875 / 5,940 RPM**, and all 25 active samples held **45 / 45 / 50 W**. Factory automatic control was confirmed after boost was cleared. The final installer was checked read-only and in simulation, including the UI behavior for a simulated power deviation.

Extract the Windows x64 installer ZIP and run `Install-SigningCertificate.bat` or the accompanying PowerShell script. It verifies the files and asks whether to trust the certificate before opening Setup.

## 简体中文

- 新增 BIOS `N.1.14MRO50`／EC `2.12` 一键强冷。程序继续自动识别 BIOS 和 EC，保留 EC 1.32 原有行为。
- EC 2.12 强冷要求插电、处于原厂平衡档，且官方服务运行。约七秒后开始自动关闭，发现 SPL／sPPT／fPPT 偏离时提前关闭并核对原厂自动调速。不写功耗、不切档、不停官方服务，保留温控保护。
- **EC 2.12 实机强冷只验证了一次，历时 7.18 秒。** 双风扇最高 **5875／5940 RPM**，强冷期间 25 次采样均为 **45／45／50 W**，已确认关闭后恢复原厂自动调速。正式安装版只做了只读和模拟验证，其中包括功耗偏离后的界面反馈。

解压 Windows x64 安装 ZIP，运行 `Install-SigningCertificate.bat` 或同目录的 PowerShell 脚本。脚本会校验文件并询问是否信任证书，然后打开安装程序。

[Hardware validation / 实机验证记录](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.0.7/hardware-validation-plan.md) · [Runtime sources and licenses / 运行库源码和许可](https://github.com/lronkitty/wujie14x-fan-curves/blob/v1.0.7/installer/RUNTIME-SOURCES.md)

---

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
