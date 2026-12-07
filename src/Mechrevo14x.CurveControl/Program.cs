using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Mechrevo14x.CurveControl;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(false);
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mechrevo14x");
string state = LoginTask.Installed ? Path.Combine(LoginTask.InstallPath, "state") : legacy;
string legacyCurve = Path.Combine(legacy, "curve-recovery.json");
string legacyBoost = Path.Combine(legacy, "boost-recovery.json");
string journal = Path.Combine(state, "curve-recovery.json");
string boostJournal = Path.Combine(state, "boost-recovery.json");
bool guardedCurve = false;
bool HasRecovery() => File.Exists(journal) || File.Exists(boostJournal) ||
    (!guardedCurve && (File.Exists(legacyCurve) || File.Exists(legacyBoost)));
bool preservePower = args is ["session", "--preserve-power"];
bool loginTask = args is ["login-enable"] or ["login-disable"] or ["login-status"] or ["login-remove-all"];
bool scheduledRecovery = args is ["recover", "--scheduled-login"];
if (!preservePower && !loginTask && !scheduledRecovery &&
    args is not ["session"] and not ["boost"] and not ["recover"] and not ["status"] and not ["monitor"]) return 2;

try
{
    using var identity = WindowsIdentity.GetCurrent();
    bool elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    if (loginTask)
    {
        bool enabled = LoginTask.Configure(args[0], identity, elevated);
        Emit(enabled ? "login_enabled" : "login_disabled");
        return 0;
    }
    if (LoginTask.Installed && Directory.Exists(state) && (File.GetAttributes(state) & FileAttributes.ReparsePoint) != 0)
        throw new InvalidOperationException("The protected application state directory is redirected.");
    FirmwareProfile profileFirmware = FirmwareProfile.Detect();
    guardedCurve = profileFirmware.GuardedCurve;
    journal = Path.Combine(state, profileFirmware.CurveJournal);
    boostJournal = Path.Combine(state, profileFirmware.BoostJournal);
    Emit("firmware", firmware: new { profileFirmware.Bios, profileFirmware.Ec, CanControl = true, profileFirmware.CanBoost });
    if (args[0] is "status" or "monitor")
    {
        bool readSmu = elevated;
        using var monitor = new Hardware(profileFirmware, openSmu: readSmu);
        Task<string?>? command = args[0] == "monitor" ? Task.Run(() => Console.ReadLine()) : null;
        if (readSmu) monitor.InitializeSmu();
        bool first = true;
        int period = 1000;
        while (true)
        {
            var interval = Stopwatch.StartNew();
            try
            {
                if (readSmu) Emit("sample", telemetry: monitor.Sample());
                else Emit("partial", first ? "已读取温度与转速。读取 SMU 功耗限制需要管理员权限。" : null, monitor.ReadFans());
                if (first && HasRecovery())
                    Emit("recovery", guardedCurve ? "检测到恢复记录，应用前会检查 EC 状态。" : "存在上次会话的恢复记录，请先恢复原厂状态。");
                first = false;
            }
            catch (Exception error) when (command != null && error is IOException or InvalidOperationException)
            {
                Emit("monitor_error", error.Message);
            }
            if (command is null) break;
            while (command.Wait(Math.Max(0, period - (int)interval.ElapsedMilliseconds)))
            {
                string? request = command.Result;
                if (request is not ("slow" or "fast")) return 0;
                int requestedPeriod = request == "slow" ? 10000 : 1000;
                command = Task.Run(() => Console.ReadLine());
                // Refresh immediately when the window returns to the foreground.
                if (period != requestedPeriod && requestedPeriod == 1000)
                {
                    period = requestedPeriod;
                    break;
                }
                period = requestedPeriod;
            }
        }
        return 0;
    }
    if (args[0] == "boost") profileFirmware.VerifyBoost();
    if (!elevated)
        throw new InvalidOperationException("请以管理员身份运行曲线控制程序。");
    using var mutex = new Mutex(false, @"Global\Mechrevo14x.Boost.WUJIE14XA");
    try
    {
        if (!guardedCurve && args[0] == "recover" && LoginTask.Installed)
        {
            if (!File.Exists(boostJournal) && File.Exists(legacyBoost))
            {
                if ((File.GetAttributes(legacy) & FileAttributes.ReparsePoint) != 0 ||
                    (File.GetAttributes(legacyBoost) & FileAttributes.ReparsePoint) != 0)
                    throw new InvalidOperationException("The previous boost recovery file is redirected.");
                boostJournal = legacyBoost;
            }
            if (File.Exists(legacyCurve))
            {
                if (scheduledRecovery)
                    throw new InvalidOperationException("旧版曲线恢复记录需要手动恢复一次，未自动应用曲线。");
                if (!File.Exists(journal)) journal = legacyCurve;
            }
        }
        if (!mutex.WaitOne(0)) throw new InvalidOperationException("另一个风扇控制程序正在占用设备。");
    }
    catch (AbandonedMutexException) { }

    try
    {
        if (args[0] == "recover" && File.Exists(boostJournal))
        {
            var saved = JsonSerializer.Deserialize<BoostSnapshot>(File.ReadAllBytes(boostJournal), json)
                ?? throw new InvalidOperationException("恢复记录无法读取。");
            using (var ecOnly = new Hardware(profileFirmware, openSmu: false)) ClearBoost(ecOnly, saved);
            using var verifier = new Hardware(profileFirmware);
            VerifyRestoredPower(verifier, saved.Power, "已关闭强冷并核对原厂功耗。", "已关闭强冷，当前 SMU 功耗与开启前不同。",
                guardedCurve ? boostJournal : null);
            if (!File.Exists(journal)) return 0;
        }
        if (args[0] == "recover" && !HasRecovery())
        {
            Emit("restored", "没有待恢复的曲线会话。");
            return 0;
        }
        using var hardware = new Hardware(profileFirmware);
        if (args[0] == "recover")
        {
            if (!File.Exists(journal)) { Emit("info", "没有待恢复的曲线会话。"); return 0; }
            var saved = JsonSerializer.Deserialize<Snapshot>(File.ReadAllBytes(journal), json)
                ?? throw new InvalidOperationException("恢复记录无法读取。");
            Restore(hardware, saved);
            return 0;
        }
        if (args[0] == "session" && guardedCurve && File.Exists(journal) && !File.Exists(boostJournal))
        {
            var previous = JsonSerializer.Deserialize<Snapshot>(File.ReadAllBytes(journal), json)
                ?? throw new InvalidOperationException("恢复记录无法读取。");
            ValidateSnapshot(hardware, previous);
            if (hardware.Read(Hardware.Custom) == previous.Custom && hardware.ReadTable().SequenceEqual(previous.Original))
            {
                File.Delete(journal);
                Emit("step", "已确认 EC 使用原厂曲线，已清理过期恢复记录。");
            }
        }
        if (HasRecovery()) throw new InvalidOperationException("存在待恢复的会话，请先点击恢复原厂。");
        if (args[0] == "boost")
        {
            RunBoost(hardware, Task.Run(() => Console.ReadLine()));
            return 0;
        }
        var profile = ReadCurve(Console.ReadLine() ?? throw new InvalidOperationException("缺少曲线配置。"));
        RunSession(hardware, profile, Task.Run(() => Console.ReadLine()), preservePower);
        return 0;
    }
    finally { mutex.ReleaseMutex(); }
}
catch (Exception error)
{
    Emit("error", error.Message);
    return 1;
}

CurveProfile ReadCurve(string line)
{
    var profile = JsonSerializer.Deserialize<CurveProfile>(line, json)
        ?? throw new InvalidOperationException("曲线配置无法读取。");
    profile.Validate();
    return profile;
}

void SaveJournal<T>(string path, T saved, bool replace = false)
{
    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
    string pending = path + ".new";
    using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
    {
        JsonSerializer.Serialize(stream, saved, json);
        stream.Flush(flushToDisk: true);
    }
    File.Move(pending, path, overwrite: replace);
}

void RunBoost(Hardware hardware, Task stop)
{
    bool guardedBoost = hardware.Firmware.GuardedCurve;
    if (guardedBoost && !LoginTask.Installed)
    {
        string installedState = Path.Combine(LoginTask.InstallPath, "state");
        if (File.Exists(Path.Combine(installedState, hardware.Firmware.CurveJournal)) ||
            File.Exists(Path.Combine(installedState, hardware.Firmware.BoostJournal)))
            throw new InvalidOperationException("安装版存在待恢复的 EC 2.12 会话。");
    }
    int custom = hardware.Read(Hardware.Custom);
    int[] services = Hardware.ServiceIds();
    if ((custom & Hardware.CustomMask) != 0 || services.Length != 2)
        throw new InvalidOperationException("开启强冷前需要恢复原厂曲线，并保持官方服务运行。");
    var guard = new Guard(hardware, services, hardware.ReadPowerFields(), custom);
    guard.Verify(false);
    Telemetry first = hardware.Sample();
    if (stop.Wait(300)) return;
    Telemetry baseline = hardware.Sample();
    if (!baseline.Power.Matches(first.Power) || !baseline.Power.IsPositive)
        throw new InvalidOperationException("原厂功耗正在变化，无法保存一致的基线。");
    guard.Verify(false);
    if (stop.IsCompleted) return;
    Emit("baseline", "已读取原厂功耗限制。", baseline);
    var saved = new BoostSnapshot(1, baseline.Power, hardware.Firmware.Id,
        guardedBoost ? Hardware.MachineId : null);
    SaveJournal(boostJournal, saved);
    bool requested = false;
    try
    {
        if (stop.IsCompleted) return;
        guard.Verify(false);
        var clock = Stopwatch.StartNew();
        if (guardedBoost) Emit("boost_attempt", "正在请求强冷。", baseline);
        requested = true;
        hardware.SetBoost(true);
        long previous = clock.ElapsedMilliseconds;
        for (bool firstSample = true; !stop.IsCompleted; firstSample = false)
        {
            if (clock.ElapsedMilliseconds - previous > 4500)
                throw new InvalidOperationException("检测到会话暂停或休眠，正在恢复原厂控制。");
            // Reserve time for the last telemetry read and clearing the request.
            if (guardedBoost && clock.ElapsedMilliseconds >= 7000)
            {
                Emit("info", "EC 2.12 强冷时限已到，正在关闭强冷。");
                break;
            }
            guard.Verify(false, boost: true);
            Telemetry current = hardware.Sample();
            if (!current.Power.Matches(baseline.Power))
            {
                Emit("boost_power_deviation", telemetry: current);
                throw new InvalidOperationException("强冷期间功耗偏离基线，正在关闭强冷。");
            }
            previous = clock.ElapsedMilliseconds;
            Emit(firstSample ? "boost_active" : "sample", telemetry: current);
            stop.Wait(guardedBoost ? 150 : 650);
        }
    }
    catch (Exception error) { Emit("warning", error.Message); }
    finally
    {
        if (requested)
        {
            if (guardedBoost) Emit("boost_clear", "正在撤回强冷。");
            ClearBoost(hardware, saved);
            if (guardedBoost)
                Emit("boost_cleared", "已读回强冷请求位和状态位关闭。");
            VerifyRestoredPower(hardware, saved.Power, "已关闭强冷并核对原厂功耗。", "已关闭强冷，当前 SMU 功耗与开启前不同。",
                guardedBoost ? boostJournal : null);
        }
        else File.Delete(boostJournal);
    }
}

void ClearBoost(Hardware hardware, BoostSnapshot saved)
{
    hardware.Firmware.VerifyBoost();
    hardware.Firmware.VerifyJournal(saved.Firmware);
    if (saved.Version != 1 || saved.Power?.IsPositive != true ||
        (hardware.Firmware.GuardedCurve && saved.Machine != Hardware.MachineId))
        throw new InvalidOperationException("恢复记录的格式无效。");
    hardware.SetBoost(false);
    if (!hardware.Firmware.GuardedCurve) File.Delete(boostJournal);
}

void RunSession(Hardware hardware, CurveProfile profile, Task<string?> command, bool preservePower)
{
    bool Stopping() => command.IsCompleted && command.GetAwaiter().GetResult() is null or "stop";
    bool isGuarded = hardware.Firmware.GuardedCurve;
    bool prohibitPowerWrites = preservePower || isGuarded;
    bool onAc = hardware.OnAc;
    int custom = hardware.Read(Hardware.Custom);
    byte[] original = hardware.ReadTable();
    int[] services = Hardware.ServiceIds();
    if ((!isGuarded && !onAc) || hardware.SavedMode != 1 || hardware.Read(Hardware.Mode) != 0 ||
        (custom & Hardware.CustomMask) != 0 || hardware.BoostActive || hardware.ProtectionActive || services.Length != 2 ||
        (hardware.Read(0x0741) & 1) == 0 || (hardware.Read(0x07C6) & 4) == 0)
        throw new InvalidOperationException(isGuarded ? "EC 2.12 要求原厂平衡档、强冷关闭且官方服务运行。" :
            "应用要求插电、原厂平衡档、强冷关闭且官方服务运行。检测到的状态不符合已验证配置。");

    int[] powerFields = hardware.ReadPowerFields();
    if (isGuarded && (powerFields.Any(value => value != 0) || PendingRomExport(original)))
        throw new InvalidOperationException("检测到功耗覆盖或原厂正在导出曲线，未应用 EC 2.12 曲线。");
    var guard = new Guard(hardware, services, powerFields, custom, onAc);
    guard.Verify(false);

    Telemetry first = hardware.Sample();
    Thread.Sleep(300);
    Telemetry baseline = hardware.Sample();
    if (!baseline.Power.Matches(first.Power) || !baseline.Power.IsPositive ||
        !hardware.ReadTable().SequenceEqual(original))
        throw new InvalidOperationException("原厂功耗或曲线正在变化，无法保存一致的基线。");
    Emit("baseline", "已读取原厂功耗限制。", baseline);
    var saved = new Snapshot(1, custom, original, profile.Encode(original), baseline.Power, hardware.Firmware.Id,
        isGuarded ? Hardware.MachineId : null);
    bool StageTable(byte[] before, byte[] target)
    {
        for (int i = 0; i < target.Length; i++)
        {
            if (Stopping()) return false;
            if ((i & 7) == 0) guard.Verify(false);
            int address = Hardware.Table + i;
            if (hardware.Read(Hardware.Custom) != custom || hardware.Read(address) != before[i])
                throw new InvalidOperationException("写表期间检测到其他风扇控制操作。");
            if (target[i] != before[i]) hardware.Write(address, target[i]);
        }
        if (!hardware.ReadTable().SequenceEqual(target))
            throw new InvalidOperationException("曲线表读回不一致。");
        return true;
    }

    bool Activate()
    {
        hardware.Write(Hardware.Custom, custom | Hardware.CustomMask);
        // The legacy manual path reapplies the original limits once after the EC selects its policy.
        var settling = Stopwatch.StartNew();
        while (!prohibitPowerWrites && settling.ElapsedMilliseconds < 1400)
        {
            command.Wait(150);
            if (Stopping()) return false;
            guard.Verify(true);
            if (!hardware.Sample().Power.Matches(baseline.Power)) break;
        }
        if (Stopping()) return false;
        guard.Verify(true);
        if (!prohibitPowerWrites) hardware.ApplyPower(baseline.Power);
        return true;
    }

    guard.Verify(false);
    if (Stopping()) return;

    SaveJournal(journal, saved);
    if (isGuarded) Emit("step", "已保存本机 EC 2.12 现场快照，仅控制曲线并监测 SMU 功耗。");

    bool gateRequested = false;
    try
    {
        Emit("step", "正在写入并校验风扇曲线表…");
        if (!StageTable(original, saved.Target)) return;
        if (isGuarded && !hardware.Sample().Power.Matches(baseline.Power))
            throw new InvalidOperationException("写表后功耗偏离基线，未接管曲线。");
        guard.Verify(false);
        if (Stopping()) return;
        gateRequested = true;
        Emit("step", "正在启用 EC 曲线并核对功耗…");
        if (!Activate()) return;
        bool verified = false;
        var verification = Stopwatch.StartNew();
        long previous = verification.ElapsedMilliseconds;
        while (!Stopping())
        {
            if (verification.ElapsedMilliseconds - previous > 4500)
                throw new InvalidOperationException("检测到会话暂停或休眠，正在恢复原厂控制。");
            guard.Verify(true);
            if (!hardware.ReadTable().SequenceEqual(saved.Target))
                throw new InvalidOperationException("EC 曲线被其他控制程序覆盖，正在恢复。");
            Telemetry current = hardware.Sample();
            previous = verification.ElapsedMilliseconds;
            bool matches = current.Power.Matches(baseline.Power);
            if (prohibitPowerWrites && !matches)
            {
                Emit("warning", "功耗偏离基线，正在撤回曲线。", current);
                return;
            }
            if (verified && !matches || !matches && verification.ElapsedMilliseconds > 1800 ||
                current.Power.Spl > baseline.Power.Spl + 25 || current.Power.Slow > baseline.Power.Slow + 25 || current.Power.Fast > baseline.Power.Fast + 25)
                throw new InvalidOperationException("SMU 功耗限制偏离基线，正在恢复原厂控制。");
            if (!verified && matches)
            {
                verified = true;
                Emit("active", "曲线已接管，SMU 功耗与原厂基线一致。", current);
            }
            else Emit("sample", telemetry: current);
            if (verified && command.IsCompleted)
            {
                string? change = command.GetAwaiter().GetResult();
                if (change is null or "stop") return;
                command = Task.Run(() => Console.ReadLine());
                var requested = ReadCurve(change);
                byte[] next = requested.Encode(original);
                if (!next.SequenceEqual(saved.Target))
                {
                    byte[] previousTarget = saved.Target;
                    var transition = saved with { Target = next, PreviousTarget = previousTarget };
                    guard.Verify(true);
                    if (!hardware.ReadTable().SequenceEqual(saved.Target))
                        throw new InvalidOperationException("EC 曲线被其他控制程序覆盖，正在恢复。");
                    if (Stopping()) return;
                    SaveJournal(journal, transition, replace: true);
                    saved = transition;
                    Emit("step", "正在更新曲线，保留首次保存的原厂表…");
                    hardware.Write(Hardware.Custom, custom);
                    if (!StageTable(previousTarget, next)) return;
                    if (!hardware.Sample().Power.Matches(baseline.Power))
                        throw new InvalidOperationException("功耗偏离基线，正在撤回曲线。");
                    guard.Verify(false);
                    if (Stopping()) return;
                    if (!Activate()) return;
                    current = hardware.Sample();
                    if (!prohibitPowerWrites)
                    {
                        var recheck = Stopwatch.StartNew();
                        while (!current.Power.Matches(baseline.Power) && recheck.ElapsedMilliseconds < 1400)
                        {
                            if (Stopping()) return;
                            guard.Verify(true);
                            current = hardware.Sample();
                        }
                    }
                    if (!current.Power.Matches(baseline.Power))
                        throw new InvalidOperationException("功耗偏离基线，正在撤回曲线。");
                    var completed = saved with { PreviousTarget = null };
                    SaveJournal(journal, completed, replace: true);
                    saved = completed;
                    previous = verification.ElapsedMilliseconds;
                }
                Emit("active", "已更新曲线，保留原厂恢复记录。", current);
            }
            command.Wait(isGuarded ? 150 : 900);
        }
    }
    catch (Exception error) { Emit("warning", error.Message); }
    finally { Restore(hardware, saved, gateRequested); }
}

void ValidateSnapshot(Hardware hardware, Snapshot saved)
{
    hardware.Firmware.VerifyJournal(saved.Firmware);
    if (saved.Version != 1 || saved.Original?.Length != CurveProfile.TableSize || saved.Target?.Length != CurveProfile.TableSize ||
        saved.Power?.IsPositive != true || saved.Custom is < 0 or > 255 ||
        (saved.Custom & Hardware.CustomMask) != 0 ||
        (saved.PreviousTarget is { Length: not CurveProfile.TableSize }) ||
        (hardware.Firmware.GuardedCurve &&
        (saved.Machine != Hardware.MachineId || PendingRomExport(saved.Original) || PendingRomExport(saved.Target) ||
        (saved.PreviousTarget != null && PendingRomExport(saved.PreviousTarget)))))
        throw new InvalidOperationException("恢复记录的格式无效。");
}

void Restore(Hardware hardware, Snapshot saved, bool gateRequested = false)
{
    ValidateSnapshot(hardware, saved);
    byte[] currentTable = hardware.ReadTable();
    int currentGate = hardware.Read(Hardware.Custom);
    bool ours = currentTable.SequenceEqual(saved.Target) ||
        (saved.PreviousTarget != null && currentTable.SequenceEqual(saved.PreviousTarget));
    if ((currentGate & Hardware.CustomMask) != 0)
    {
        if (!ours && (!gateRequested || hardware.SavedMode != 1 || hardware.Read(Hardware.Mode) != 0))
            throw new InvalidOperationException("当前曲线已由其他控制方接管，无法自动恢复。恢复记录已保留。");
        for (int attempt = 0; attempt < 3; attempt++)
        {
            int current = hardware.Read(Hardware.Custom);
            if ((current & Hardware.CustomMask) == 0) break;
            try { hardware.Write(Hardware.Custom, current & ~Hardware.CustomMask); }
            catch (IOException) when (attempt < 2) { Thread.Sleep(40); }
        }
    }

    bool external = false;
    for (int i = 0; i < currentTable.Length; i++)
    {
        if ((hardware.Read(Hardware.Custom) & Hardware.CustomMask) != 0)
            throw new InvalidOperationException("恢复期间重新进入了自定义模式，恢复记录已保留。");
        int address = Hardware.Table + i;
        int current = hardware.Read(address);
        if (current == saved.Original[i]) continue;
        if (current != saved.Target[i] && current != saved.PreviousTarget?[i]) { external = true; continue; }
        for (int retry = 0; retry < 3; retry++)
        {
            try { hardware.Write(address, saved.Original[i]); break; }
            catch (IOException) { Thread.Sleep(35); }
        }
    }
    if (external || !hardware.ReadTable().SequenceEqual(saved.Original) || (hardware.Read(Hardware.Custom) & Hardware.CustomMask) != 0)
        throw new InvalidOperationException("已请求交还自动控制，但原表读回不能确认。恢复记录已保留。");

    VerifyRestoredPower(hardware, saved.Power, "已恢复原厂曲线与功耗。",
        "已恢复原厂自动调速，当前 SMU 功耗仍与应用前不同，功耗由原厂策略接管。", journal);
}

static bool PendingRomExport(byte[] table) => table[93] == 0xFD || table[94] == 0xC9;

void VerifyRestoredPower(Hardware hardware, PowerLimits baseline, string success, string mismatch, string? recoveryPath = null)
{
    int consecutive = 0;
    for (int attempt = 0; attempt < 12; attempt++)
    {
        Telemetry current = hardware.Sample();
        consecutive = current.Power.Matches(baseline) ? consecutive + 1 : 0;
        if (consecutive == 3)
        {
            if (recoveryPath != null) File.Delete(recoveryPath);
            Emit("restored", success, current);
            return;
        }
        Thread.Sleep(300);
    }
    if (recoveryPath != null) File.Delete(recoveryPath);
    throw new InvalidOperationException(mismatch);
}

void Emit(string kind, string? message = null, object? telemetry = null, object? firmware = null) =>
    Console.WriteLine(JsonSerializer.Serialize(new { kind, message, telemetry, firmware }, json));

internal sealed record Snapshot(int Version, int Custom, byte[] Original, byte[] Target, PowerLimits Power,
    string? Firmware = null, Guid? Machine = null, byte[]? PreviousTarget = null);
internal sealed record BoostSnapshot(int Version, PowerLimits Power, string? Firmware = null, Guid? Machine = null);

internal sealed class Guard(Hardware hardware, int[] services, int[] powerFields, int custom, bool expectedAc = true)
{
    internal void Verify(bool active, bool boost = false)
    {
        if (hardware.OnAc != expectedAc || hardware.SavedMode != 1 || hardware.Read(Hardware.Mode) != (boost ? Hardware.BoostMask : 0) ||
            hardware.BoostReported != boost || hardware.ProtectionActive || !Hardware.ServiceIds().SequenceEqual(services) ||
            !hardware.ReadPowerFields().SequenceEqual(powerFields) || (hardware.Read(0x0741) & 1) == 0 ||
            (hardware.Read(0x07C6) & 4) == 0 || hardware.Read(Hardware.Custom) != (active ? custom | Hardware.CustomMask : custom))
            throw new InvalidOperationException("供电、档位、温控状态或 EC 控制权有变化，正在恢复原厂控制。");
    }
}
