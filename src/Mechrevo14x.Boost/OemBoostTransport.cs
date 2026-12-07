using System;
using System.ComponentModel;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace FanControl.Mechrevo14x;

internal interface IBoostTransport
{
    T Use<T>(Func<BoostController, T> operation);
}

internal sealed class OemBoostTransport : IBoostTransport
{
    internal static bool SupportsWrites()
    {
        using var search = new ManagementObjectSearcher(
            "SELECT SMBIOSBIOSVersion, EmbeddedControllerMajorVersion, EmbeddedControllerMinorVersion FROM Win32_BIOS");
        using ManagementObjectCollection results = search.Get();
        foreach (ManagementObject bios in results)
        {
            using (bios)
            {
                if (string.Equals(bios["SMBIOSBIOSVersion"] as string, "N.1.13MRO14", StringComparison.OrdinalIgnoreCase) &&
                    bios["EmbeddedControllerMajorVersion"]?.ToString() == "1" &&
                    bios["EmbeddedControllerMinorVersion"]?.ToString() == "32")
                    return true;
            }
        }
        return false;
    }

    public T Use<T>(Func<BoostController, T> operation) => Use((controller, _) => operation(controller));

    internal T Use<T>(Func<BoostController, SafeFileHandle, T> operation)
    {
        using var mutex = new Mutex(false, @"Global\Mechrevo14x.Boost.WUJIE14XA");
        try
        {
            if (!mutex.WaitOne(TimeSpan.FromSeconds(3)))
                throw new InvalidOperationException("Another boost command is running.");
        }
        catch (AbandonedMutexException)
        {
            // The mutex is owned. Each operation reads the current EC state before writing.
        }

        try
        {
            using SafeFileHandle handle = OemAcpiRpmSource.OpenDevice();
            if (handle.IsInvalid)
                throw new Win32Exception(Marshal.GetLastWin32Error(), "Could not open the OEM ACPI driver.");

            var controller = new BoostController(address => ReadByte(handle, address),
                value => WriteMode(handle, value), () => Thread.Sleep(100));
            return operation(controller, handle);
        }
        finally
        {
            mutex.ReleaseMutex();
        }
    }

    private static byte ReadByte(SafeFileHandle handle, int address) =>
        OemAcpiRpmSource.ReadByte(handle, address)
        ?? throw new InvalidOperationException($"Could not read OEM EC register 0x{address:X4}.");

    private static void WriteMode(SafeFileHandle handle, byte value)
    {
        int[] input = { BoostController.ModeRegister, value };
        if (!DeviceIoControl(handle, 0x9C40A48C, input, 8, out _, 4, out _, IntPtr.Zero))
            throw new Win32Exception(Marshal.GetLastWin32Error(), "The OEM driver rejected the boost write.");
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool DeviceIoControl(SafeFileHandle device, uint code, [In] int[] input,
        int inputLength, out int output, int outputLength, out uint returned, IntPtr overlapped);
}
