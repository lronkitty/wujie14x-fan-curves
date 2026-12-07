using System;
using System.IO;
using System.Security;
using System.Security.Cryptography;
using Microsoft.Win32;

namespace FanControl.Mechrevo14x;

internal static class SupportedHardware
{
    internal const string ApprovedDriverSha256 =
        "E9840521975E9073881A488F9E978A18C93AED44C57FE2382B1D513FD27126E2";

    internal static bool Matches(string? manufacturer, string? model, string? board, string? cpu) =>
        string.Equals(manufacturer?.Trim(), "MECHREVO", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(model?.Trim(), "WUJIE14XA", StringComparison.OrdinalIgnoreCase) &&
        string.Equals(board?.Trim(), "WUJIE14-GX4HRXL", StringComparison.OrdinalIgnoreCase) &&
        cpu?.IndexOf("AMD Ryzen 7 8845HS", StringComparison.OrdinalIgnoreCase) >= 0;

    internal static IFanRpmSource? CreateRpmSource(Action<string> log)
    {
        if (!Environment.Is64BitProcess)
            return null;

        try
        {
            using var bios = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
            using var cpu = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            if (!Matches(bios?.GetValue("SystemManufacturer") as string,
                         bios?.GetValue("SystemProductName") as string,
                         bios?.GetValue("BaseBoardProduct") as string,
                         cpu?.GetValue("ProcessorNameString") as string))
                return null;

            string path = Path.Combine(Environment.SystemDirectory, @"drivers\UWACPIDriver.sys");
            using var stream = File.OpenRead(path);
            using var sha = SHA256.Create();
            string hash = BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "");
            if (!string.Equals(hash, ApprovedDriverSha256, StringComparison.OrdinalIgnoreCase))
            {
                log("MECHREVO RPM: installed UWACPIDriver is outside the reviewed package.");
                return null;
            }

            return new OemAcpiRpmSource();
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException ||
                                   ex is SecurityException || ex is CryptographicException)
        {
            log("MECHREVO RPM: could not verify the OEM driver: " + ex.Message);
            return null;
        }
    }
}
