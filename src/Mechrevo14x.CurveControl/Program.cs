using System.Diagnostics;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using Mechrevo14x.CurveControl;

Console.InputEncoding = Encoding.UTF8;
Console.OutputEncoding = new UTF8Encoding(false);
var json = new JsonSerializerOptions(JsonSerializerDefaults.Web);
string journal = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Mechrevo14x", "curve-recovery.json");
if (args is not ["session"] and not ["recover"] and not ["status"] and not ["monitor"]) return 2;

try
{
    using var identity = WindowsIdentity.GetCurrent();
    bool elevated = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
    if (args[0] is "status" or "monitor")
    {
        using var monitor = new Hardware(openSmu: elevated);
        Task<string?>? command = args[0] == "monitor" ? Task.Run(() => Console.ReadLine()) : null;
        if (elevated) monitor.InitializeSmu();
        bool first = true;
        int period = 1000;
        while (true)
        {
            var interval = Stopwatch.StartNew();
            try
            {
                if (elevated) Emit("sample", telemetry: monitor.Sample());
                else Emit("partial", first ? "已读取温度与转速。读取 SMU 功耗限制需要管理员权限。" : null, monitor.ReadFans());
                if (first && File.Exists(journal)) Emit("recovery", "存在上次会话的恢复记录，请先恢复原厂状态。");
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
    if (!elevated)
        throw new InvalidOperationException("请以管理员身份运行曲线控制程序。");
    using var mutex = new Mutex(false, @"Global\Mechrevo14x.Boost.WUJIE14XA");
    try
    {
        if (!mutex.WaitOne(0)) throw new InvalidOperationException("另一个风扇控制程序正在占用设备。");
    }
    catch (AbandonedMutexException) { }

    try
    {
        using var hardware = new Hardware();
        if (args[0] == "recover")
        {
            if (!File.Exists(journal)) { Emit("info", "没有待恢复的曲线会话。"); return 0; }
            var saved = JsonSerializer.Deserialize<Snapshot>(File.ReadAllBytes(journal), json)
                ?? throw new InvalidOperationException("恢复记录无法读取。");
            Restore(hardware, saved);
            return 0;
        }
        if (File.Exists(journal)) throw new InvalidOperationException("存在待恢复的会话，请先点击恢复原厂。");
        string line = Console.ReadLine() ?? throw new InvalidOperationException("缺少曲线配置。");
        var profile = JsonSerializer.Deserialize<CurveProfile>(line, json)
            ?? throw new InvalidOperationException("曲线配置无法读取。");
        profile.Validate();
        // A second line or pipe EOF requests restoration. This also covers a GUI process crash.
        Task stop = Task.Run(() => Console.ReadLine());
        RunSession(hardware, profile, stop);
        return 0;
    }
    finally { mutex.ReleaseMutex(); }
}
catch (Exception error)
{
    Emit("error", error.Message);
    return 1;
}

void RunSession(Hardware hardware, CurveProfile profile, Task stop)
{
    int custom = hardware.Read(Hardware.Custom);
    byte[] original = hardware.ReadTable();
    int[] services = Hardware.ServiceIds();
    if (!hardware.OnAc || hardware.SavedMode != 1 || hardware.Read(Hardware.Mode) != 0 ||
        (custom & Hardware.CustomMask) != 0 || hardware.BoostActive || hardware.ProtectionActive || services.Length != 2 ||
        (hardware.Read(0x0741) & 1) == 0 || (hardware.Read(0x07C6) & 4) == 0)
        throw new InvalidOperationException("应用要求插电、原厂平衡档、强冷关闭且官方服务运行。检测到的状态不符合已验证配置。");

    Telemetry first = hardware.Sample();
    Thread.Sleep(300);
    Telemetry baseline = hardware.Sample();
    if (!baseline.Power.Matches(first.Power) || baseline.Power.Spl == 0 || baseline.Power.Slow == 0 || baseline.Power.Fast == 0 ||
        !hardware.ReadTable().SequenceEqual(original))
        throw new InvalidOperationException("原厂功耗或曲线正在变化，无法保存一致的基线。");
    Emit("baseline", "已读取原厂功耗限制。", baseline);
    var saved = new Snapshot(1, custom, original, profile.Encode(original), baseline.Power);
    var guard = new Guard(hardware, services, hardware.ReadPowerFields(), custom);
    guard.Verify(false);
    if (stop.IsCompleted) return;

    Directory.CreateDirectory(Path.GetDirectoryName(journal)!);
    string pending = journal + ".new";
    using (var stream = new FileStream(pending, FileMode.Create, FileAccess.Write, FileShare.None))
    {
        JsonSerializer.Serialize(stream, saved, json);
        stream.Flush(flushToDisk: true);
    }
    File.Move(pending, journal);

    bool gateRequested = false;
    try
    {
        for (int i = 0; i < saved.Target.Length; i++)
        {
            if (stop.IsCompleted) return;
            if ((i & 7) == 0) guard.Verify(false);
            if (hardware.Read(Hardware.Custom) != custom || hardware.Read(Hardware.Table + i) != original[i])
                throw new InvalidOperationException("写表期间检测到其他风扇控制操作。");
            if (saved.Target[i] != original[i]) hardware.Write(Hardware.Table + i, saved.Target[i]);
        }
        if (!hardware.ReadTable().SequenceEqual(saved.Target)) throw new InvalidOperationException("曲线表读回不一致。");
        guard.Verify(false);
        if (stop.IsCompleted) return;
        gateRequested = true;
        hardware.Write(Hardware.Custom, custom | Hardware.CustomMask);

        // Give the EC time to select its new policy before the one-time MP1 request.
        var settling = Stopwatch.StartNew();
        while (settling.ElapsedMilliseconds < 1400)
        {
            if (stop.Wait(150)) return;
            guard.Verify(true);
            if (!hardware.Sample().Power.Matches(baseline.Power)) break;
        }
        if (stop.IsCompleted) return;
        guard.Verify(true);
        hardware.ApplyPower(baseline.Power);
        bool verified = false;
        var verification = Stopwatch.StartNew();
        long previous = verification.ElapsedMilliseconds;
        while (!stop.IsCompleted)
        {
            if (verification.ElapsedMilliseconds - previous > 4500)
                throw new InvalidOperationException("检测到会话暂停或休眠，正在恢复原厂控制。");
            guard.Verify(true);
            if (!hardware.ReadTable().SequenceEqual(saved.Target))
                throw new InvalidOperationException("EC 曲线被其他控制程序覆盖，正在恢复。");
            Telemetry current = hardware.Sample();
            previous = verification.ElapsedMilliseconds;
            bool matches = current.Power.Matches(baseline.Power);
            if (verified && !matches || !matches && verification.ElapsedMilliseconds > 1800 ||
                current.Power.Spl > baseline.Power.Spl + 25 || current.Power.Slow > baseline.Power.Slow + 25 || current.Power.Fast > baseline.Power.Fast + 25)
                throw new InvalidOperationException("SMU 功耗限制偏离基线，正在恢复原厂控制。");
            if (!verified && matches)
            {
                verified = true;
                Emit("active", "曲线已接管，SMU 功耗与原厂基线一致。", current);
            }
            else Emit("sample", telemetry: current);
            stop.Wait(900);
        }
    }
    catch (Exception error) { Emit("warning", error.Message); }
    finally { Restore(hardware, saved, gateRequested); }
}

void Restore(Hardware hardware, Snapshot saved, bool gateRequested = false)
{
    if (saved.Version != 1 || saved.Original.Length != CurveProfile.TableSize || saved.Target.Length != CurveProfile.TableSize ||
        (saved.Custom & Hardware.CustomMask) != 0)
        throw new InvalidOperationException("恢复记录的格式无效。");

    byte[] currentTable = hardware.ReadTable();
    int currentGate = hardware.Read(Hardware.Custom);
    bool ours = currentTable.SequenceEqual(saved.Target);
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
        if (current != saved.Target[i]) { external = true; continue; }
        for (int retry = 0; retry < 3; retry++)
        {
            try { hardware.Write(address, saved.Original[i]); break; }
            catch (IOException) { Thread.Sleep(35); }
        }
    }
    if (external || !hardware.ReadTable().SequenceEqual(saved.Original) || (hardware.Read(Hardware.Custom) & Hardware.CustomMask) != 0)
        throw new InvalidOperationException("已请求交还自动控制，但原表读回不能确认。恢复记录已保留。");

    int consecutive = 0;
    for (int attempt = 0; attempt < 12; attempt++)
    {
        Telemetry current = hardware.Sample();
        consecutive = current.Power.Matches(saved.Power) ? consecutive + 1 : 0;
        if (consecutive == 3)
        {
            File.Delete(journal);
            Emit("restored", "已恢复原厂曲线与功耗。", current);
            return;
        }
        Thread.Sleep(300);
    }
    File.Delete(journal);
    throw new InvalidOperationException("已恢复原厂自动调速，当前 SMU 功耗仍与应用前不同，功耗由原厂策略接管。");
}

void Emit(string kind, string? message = null, object? telemetry = null) =>
    Console.WriteLine(JsonSerializer.Serialize(new { kind, message, telemetry }, json));

internal sealed record Snapshot(int Version, int Custom, byte[] Original, byte[] Target, PowerLimits Power);

internal sealed class Guard(Hardware hardware, int[] services, int[] powerFields, int custom)
{
    internal void Verify(bool active)
    {
        if (!hardware.OnAc || hardware.SavedMode != 1 || hardware.Read(Hardware.Mode) != 0 ||
            hardware.BoostActive || hardware.ProtectionActive || !Hardware.ServiceIds().SequenceEqual(services) ||
            !hardware.ReadPowerFields().SequenceEqual(powerFields) || (hardware.Read(0x0741) & 1) == 0 ||
            (hardware.Read(0x07C6) & 4) == 0 || hardware.Read(Hardware.Custom) != (active ? custom | Hardware.CustomMask : custom))
            throw new InvalidOperationException("供电、档位、温控状态或 EC 控制权有变化，正在恢复原厂控制。");
    }
}
