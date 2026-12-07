using System.Diagnostics;
using System.Reflection;
using System.Runtime.Intrinsics.X86;
using LibreHardwareMonitor.PawnIo;

namespace Mechrevo14x.CurveControl;

// Hawk Point MP1 mailbox from RyzenAdj. The module's named SMU command uses
// PSMU on Hawk Point, which has a different message namespace.
internal sealed class HawkPointMp1(RyzenSmu smu) : IDisposable
{
    private const uint Message = 0x03B10528;
    private const uint Response = 0x03B10578;
    private const uint Arguments = 0x03B10998;
    private readonly Mutex pci = new(false, @"Global\Access_PCI");
    private readonly PawnIo pawn = (PawnIo?)typeof(RyzenSmu)
        .GetField("_pawnIO", BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(smu)
        ?? throw new InvalidOperationException("The pinned telemetry library has no compatible PawnIO module.");

    public uint CheckInterface()
    {
        long code = smu.GetCodeName();
        uint cpuid = unchecked((uint)X86Base.CpuId(1, 0).Eax);
        // PawnIO.Modules 0.2.2 groups model 0x75 with Phoenix (23).
        // RyzenAdj classifies the same CPUID model as Hawk Point and uses the same MP1 mailbox.
        if (!pawn.IsLoaded || code is not (23 or 30) || (cpuid & 0xFFFFFFF0) != 0x00A70F50)
            throw new InvalidOperationException("Host is outside the validated Hawk Point SMU configuration.");
        return Send(0x03, 0);
    }

    public void SubmitBaselineLimits(PowerLimits limits)
    {
        // The three setters accept milliwatts. This trial never requests more than the original limits.
        Send(0x15, (uint)limits.Fast);
        Send(0x16, (uint)limits.Slow);
        Send(0x14, (uint)limits.Spl);
    }

    private uint Send(uint message, uint value)
    {
        if (!pci.WaitOne(1500)) throw new TimeoutException("PCI bus mutex busy.");
        try
        {
            WaitResponse();
            Write(Response, 0);
            for (uint i = 0; i < 6; i++) Write(Arguments + i * 4, i == 0 ? value : 0);
            Write(Message, message);
            uint reply = WaitResponse();
            if (reply != 1) throw new IOException($"SMU rejected message 0x{message:X2}, response 0x{reply:X2}.");
            return Read(Arguments);
        }
        finally { pci.ReleaseMutex(); }
    }

    private uint WaitResponse()
    {
        var timer = Stopwatch.StartNew();
        do
        {
            uint result = Read(Response);
            if (result != 0 && result != uint.MaxValue) return result;
            Thread.Sleep(1);
        } while (timer.ElapsedMilliseconds < 250);
        throw new TimeoutException("Hawk Point MP1 mailbox did not respond.");
    }

    private uint Read(uint address)
    {
        long[] output = new long[1];
        int hr = pawn.ExecuteHr("ioctl_read_smu_register", [address], 1, output, 1, out uint count);
        if (hr != 0 || count != 1) throw new IOException($"SMU mailbox read failed (0x{hr:X8}).");
        return unchecked((uint)output[0]);
    }

    private void Write(uint address, uint value)
    {
        int hr = pawn.ExecuteHr("ioctl_write_smu_register", [address, value], 2, [], 0, out _);
        if (hr != 0) throw new IOException($"SMU mailbox write failed (0x{hr:X8}).");
    }

    public void Dispose() => pci.Dispose();
}
