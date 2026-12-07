using System;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace FanControl.Mechrevo14x;

internal interface IFanRpmSource
{
    FanRpmSample Read();
}

internal readonly struct FanRpmSample
{
    internal FanRpmSample(int? main, int? second, string? error = null)
    {
        Main = main;
        Second = second;
        Error = error;
    }

    internal int? Main { get; }
    internal int? Second { get; }
    internal string? Error { get; }
}

internal static class RpmReader
{
    internal static FanRpmSample Read(Func<int, byte?> readByte)
    {
        int? main = ReadWord(readByte, high: 0x0464, low: 0x0465);
        int? second = ReadWord(readByte, high: 0x046C, low: 0x046B);
        string? error = !main.HasValue || !second.HasValue ? "One or more RPM reads failed or changed during sampling." : null;
        return new FanRpmSample(main, second, error);
    }

    private static int? ReadWord(Func<int, byte?> readByte, int high, int low)
    {
        // The OEM interface reads one byte at a time. Retry once across a rollover.
        for (int attempt = 0; attempt < 2; attempt++)
        {
            byte? first = readByte(high);
            if (!first.HasValue)
                return null;

            byte? lastByte = readByte(low);
            if (!lastByte.HasValue)
                return null;

            byte? check = readByte(high);
            if (!check.HasValue)
                return null;

            if (first == check)
                return (first.Value << 8) | lastByte.Value;
        }

        return null;
    }
}

internal sealed class OemAcpiRpmSource : IFanRpmSource
{
    // FILE_WRITE_ACCESS is encoded even in the OEM byte-read IOCTL.
    // The handle sends only this one IOCTL, with addresses fixed by RpmReader.
    private const uint EcReadIoctl = 0x9C40A488;
    private const uint GenericRead = 0x80000000;
    private const uint GenericWrite = 0x40000000;
    private const uint ShareReadWrite = 3;
    private const uint OpenExisting = 3;

    public FanRpmSample Read()
    {
        using SafeFileHandle handle = OpenDevice();
        if (handle.IsInvalid)
            return new FanRpmSample(null, null, "ACPIDriver open failed (Win32 " + Marshal.GetLastWin32Error() + ").");

        return RpmReader.Read(address => ReadByte(handle, address));
    }

    internal static SafeFileHandle OpenDevice() =>
        CreateFile(@"\\.\ACPIDriver", GenericRead | GenericWrite, ShareReadWrite,
            IntPtr.Zero, OpenExisting, 0, IntPtr.Zero);

    internal static byte? ReadByte(SafeFileHandle handle, int address)
    {
        bool ok = DeviceIoControl(handle, EcReadIoctl, ref address, sizeof(int), out int output,
            sizeof(int), out uint returned, IntPtr.Zero);
        return ok && returned == sizeof(int) ? (byte)(output & 0xff) : (byte?)null;
    }

    [DllImport("kernel32.dll", EntryPoint = "CreateFileW", CharSet = CharSet.Unicode, SetLastError = true)]
    private static extern SafeFileHandle CreateFile(string fileName, uint desiredAccess, uint shareMode,
        IntPtr securityAttributes, uint creationDisposition, uint flagsAndAttributes, IntPtr templateFile);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint controlCode,
        ref int input, int inputSize, out int output, int outputSize, out uint bytesReturned, IntPtr overlapped);
}
