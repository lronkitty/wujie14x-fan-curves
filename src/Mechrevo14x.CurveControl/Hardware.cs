using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using LibreHardwareMonitor.PawnIo;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Mechrevo14x.CurveControl;

internal sealed record PowerLimits(int Spl, int Slow, int Fast)
{
    internal bool IsPositive => Spl > 0 && Slow > 0 && Fast > 0;
    internal bool Matches(PowerLimits other) => Math.Abs(Spl - other.Spl) <= 25 &&
        Math.Abs(Slow - other.Slow) <= 25 && Math.Abs(Fast - other.Fast) <= 25;
}

internal sealed record FanReadings(int Temperature, int MainRpm, int SecondRpm, bool FanLinked);
internal sealed record Telemetry(int Temperature, int MainRpm, int SecondRpm, bool FanLinked, PowerLimits Power);

internal sealed class Hardware : IDisposable
{
    internal const int Mode = 0x0751;
    internal const int BoostMask = 0x40;
    internal const int Custom = 0x0727;
    internal const int CustomMask = 0x40;
    internal const int Table = 0x0F00;
    private readonly OemEc ec;
    private readonly RyzenSmu? smu;
    private readonly HawkPointMp1? mp1;
    private bool initialized;
    internal FirmwareProfile Firmware { get; }

    internal Hardware(FirmwareProfile firmware, bool openSmu = true)
    {
        Firmware = firmware;
        using var driver = File.OpenRead(Path.Combine(Environment.SystemDirectory, "drivers", "UWACPIDriver.sys"));
        if (Convert.ToHexString(SHA256.HashData(driver)) != "E9840521975E9073881A488F9E978A18C93AED44C57FE2382B1D513FD27126E2")
            throw new InvalidOperationException("OEM 驱动版本与已验证配置不同。");
        ec = new OemEc();
        if (!openSmu) return;
        try
        {
            smu = new RyzenSmu();
            try { if (!firmware.GuardedCurve) mp1 = new HawkPointMp1(smu); }
            catch { smu.Close(); throw; }
        }
        catch { ec.Dispose(); throw; }
    }

    internal bool OnAc => GetSystemPowerStatus(out byteFields data) && data.AcLineStatus is 0 or 1
        ? data.AcLineStatus == 1 : throw new IOException("无法核对当前供电状态。");
    internal int SavedMode => (int?)Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\OEM\GamingCenter2", "FanMode", null) ?? -1;
    internal static Guid MachineId => Guid.TryParse((string?)Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Cryptography", "MachineGuid", null), out Guid id)
        ? id : throw new InvalidOperationException("无法识别本机，未使用曲线恢复记录。");
    internal bool ProtectionActive => (Read(0x07A5) & 0x08) != 0;
    internal bool BoostReported => (Read(0x0768) & 0x04) != 0;
    internal bool BoostActive => (Read(Mode) & BoostMask) != 0 || BoostReported;
    internal int Read(int address) => ec.Read(address);
    internal void Write(int address, int data)
    {
        if (address == Mode) Firmware.VerifyBoost();
        if (address == 0x07C6 && !Firmware.GuardedCurve) throw new InvalidOperationException("Requires EC 2.12.");
        ec.Write(address, data);
    }

    internal void SetBoost(bool enabled)
    {
        Firmware.VerifyBoost();
        int before = Read(Mode);
        if (enabled && (before != 0 || BoostReported || ProtectionActive))
            throw new InvalidOperationException("EC 状态变化，未开启强冷。");
        int requested = enabled ? before | BoostMask : before & ~BoostMask;
        if (requested != before) Write(Mode, requested);
        for (int attempt = 0; attempt < 15; attempt++)
        {
            if (Read(Mode) != requested)
                throw new InvalidOperationException("核对强冷时 EC 档位发生变化。");
            if (BoostReported == enabled) return;
            Thread.Sleep(100);
        }
        throw new InvalidOperationException("无法确认强冷状态，恢复记录已保留。");
    }
    internal byte[] ReadTable() => Enumerable.Range(Table, CurveProfile.TableSize).Select(address => (byte)Read(address)).ToArray();
    internal int[] ReadPowerFields() => (Firmware.GuardedCurve
        ? new[] { 0x0743, 0x0745, 0x0746, 0x0783, 0x0784, 0x0785, 0x0786, 0x078B }
        : new[] { 0x0783, 0x0784, 0x0785, 0x0786 }).Select(Read).ToArray();
    internal FanReadings ReadFans() => new(Read(0x043E), ReadRpm(0x0464, 0x0465), ReadRpm(0x046C, Firmware.SecondRpmLow), (Read(0x07C5) & 0x80) == 0);

    internal static int[] ServiceIds() => Process.GetProcessesByName("GCUBridge").Concat(Process.GetProcessesByName("GCUService"))
        .Select(process => { using (process) return process.Id; }).Order().ToArray();

    internal void InitializeSmu()
    {
        if (initialized) return;
        if (smu is null) throw new InvalidOperationException("读取 SMU 功耗限制需要管理员权限。");
        smu.ResolvePmTable(out uint version, out _);
        if (version != 0x4C0008 || (!Firmware.GuardedCurve && mp1?.CheckInterface() != 14))
            throw new InvalidOperationException("SMU 接口或功耗表版本与已验证配置不同。");
        smu.UpdatePmTable();
        Thread.Sleep(1000);
        initialized = true;
    }

    internal Telemetry Sample()
    {
        InitializeSmu();
        smu!.UpdatePmTable();
        Thread.Sleep(100);
        long[] table = smu.ReadPmTable(3);
        var power = new PowerLimits(ToMilliwatts(table[0]), ToMilliwatts(table[2]), ToMilliwatts(table[1]));
        FanReadings fans = ReadFans();
        return new Telemetry(fans.Temperature, fans.MainRpm, fans.SecondRpm, fans.FanLinked, power);
    }

    internal void ApplyPower(PowerLimits limits)
    {
        if (Firmware.GuardedCurve || mp1 is null)
            throw new InvalidOperationException("当前曲线配置禁止写入 SMU 功耗限制。");
        mp1.SubmitBaselineLimits(limits);
    }

    private int ReadRpm(int high, int low)
    {
        int first = Read(high), last = Read(low);
        return first == Read(high) ? (first << 8) | last : -1;
    }

    private static int ToMilliwatts(long word)
    {
        float watts = BitConverter.Int32BitsToSingle(unchecked((int)word));
        if (!float.IsFinite(watts) || watts is < 0 or > 200)
            throw new InvalidOperationException("SMU 返回了无法验证的功耗读数。");
        return (int)MathF.Round(watts * 1000);
    }

    public void Dispose()
    {
        mp1?.Dispose();
        smu?.Close();
        ec.Dispose();
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct byteFields
    {
        public byte AcLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag;
        public uint BatteryLifeTime, BatteryFullLifeTime;
    }

    [DllImport("kernel32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetSystemPowerStatus(out byteFields status);
}

internal sealed class OemEc : IDisposable
{
    private readonly SafeFileHandle handle = Open(@"\\.\ACPIDriver", 0xC0000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero);

    internal int Read(int address)
    {
        if (!ReadIoctl(handle, 0x9C40A488, ref address, 4, out int data, 4, out uint count, IntPtr.Zero) || count != 4)
            throw new IOException($"EC 读取失败（{address:X4}）。请确认程序已用管理员权限运行。");
        return data & 255;
    }

    internal void Write(int address, int data)
    {
        if (address is not (Hardware.Custom or Hardware.Mode or 0x07C6) && address is not (>= Hardware.Table and < Hardware.Table + CurveProfile.TableSize))
            throw new InvalidOperationException("EC 地址超出风扇控制范围。");
        if (address == 0x07C6 && (Read(Hardware.Custom) != 0 || (Read(address) ^ data) != 4))
            throw new InvalidOperationException("AP gate changed or Custom active.");
        if (address == Hardware.Custom && ((Read(address) ^ data) & ~Hardware.CustomMask) != 0)
            throw new InvalidOperationException("接管请求包含无关位变更。");
        if (address == Hardware.Mode && ((Read(address) ^ data) & ~Hardware.BoostMask) != 0)
            throw new InvalidOperationException("强冷请求包含无关位变更。");
        if (!WriteIoctl(handle, 0x9C40A48C, [address, data], 8, out _, 4, out _, IntPtr.Zero) || Read(address) != data)
            throw new IOException($"EC 写入或读回失败（{address:X4}）。");
    }

    public void Dispose() => handle.Dispose();

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode)]
    private static extern SafeFileHandle Open(string name, uint access, uint share, IntPtr security, uint creation, uint flags, IntPtr template);
    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    private static extern bool ReadIoctl(SafeFileHandle handle, uint code, ref int input, int length, out int data, int capacity, out uint count, IntPtr overlapped);
    [DllImport("kernel32.dll", EntryPoint = "DeviceIoControl", SetLastError = true)]
    private static extern bool WriteIoctl(SafeFileHandle handle, uint code, [In] int[] input, int length, out int data, int capacity, out uint count, IntPtr overlapped);
}
