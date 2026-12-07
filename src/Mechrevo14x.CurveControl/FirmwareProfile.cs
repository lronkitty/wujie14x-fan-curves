using System.Management;
using Microsoft.Win32;

namespace Mechrevo14x.CurveControl;

internal enum CurveProtocol { LegacyRamTable132, GuardedRamTable212 }

internal sealed record FirmwareProfile(string Bios, int EcMajor, int EcMinor, int SecondRpmLow, CurveProtocol Protocol)
{
    private static readonly FirmwareProfile[] Known =
    [
        new("N.1.13MRO14", 1, 32, 0x046B, CurveProtocol.LegacyRamTable132),
        new("N.1.14MRO50", 2, 12, 0x046D, CurveProtocol.GuardedRamTable212),
    ];

    internal const string LegacyId = "N.1.13MRO14/1.32";
    public string Ec => $"{EcMajor}.{EcMinor:D2}";
    public string Id => $"{Bios}/{Ec}";
    public bool CanBoost => Protocol is CurveProtocol.LegacyRamTable132 or CurveProtocol.GuardedRamTable212;
    internal bool GuardedCurve => Protocol == CurveProtocol.GuardedRamTable212;
    internal string CurveJournal => GuardedCurve ? "curve-recovery-212.json" : "curve-recovery.json";
    internal string BoostJournal => GuardedCurve ? "boost-recovery-212.json" : "boost-recovery.json";

    internal static FirmwareProfile? Select(string? bios, int major, int minor) => Known.FirstOrDefault(profile =>
        string.Equals(bios, profile.Bios, StringComparison.OrdinalIgnoreCase) && major == profile.EcMajor && minor == profile.EcMinor);

    internal static FirmwareProfile Detect()
    {
        using var biosKey = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\BIOS");
        if (!Equals(biosKey?.GetValue("SystemProductName"), "WUJIE14XA") ||
            !Equals(biosKey?.GetValue("BaseBoardProduct"), "WUJIE14-GX4HRXL"))
            throw new InvalidOperationException("本机型号或主板与已验证配置不同。");

        string? bios = biosKey?.GetValue("BIOSVersion") as string;
        using var query = new ManagementObjectSearcher("SELECT EmbeddedControllerMajorVersion, EmbeddedControllerMinorVersion FROM Win32_BIOS");
        using var results = query.Get();
        foreach (ManagementObject result in results)
        {
            using (result)
            {
                if (int.TryParse(result["EmbeddedControllerMajorVersion"]?.ToString(), out int major) &&
                    int.TryParse(result["EmbeddedControllerMinorVersion"]?.ToString(), out int minor))
                    return Select(bios, major, minor)
                        ?? throw new InvalidOperationException($"尚无匹配的固件配置：BIOS {bios} / EC {major}.{minor:D2}。");
            }
        }
        throw new InvalidOperationException($"无法读取 EC 版本：BIOS {bios}。");
    }

    internal void VerifyJournal(string? firmware)
    {
        if ((firmware ?? LegacyId) != Id)
            throw new InvalidOperationException("恢复记录与当前 BIOS/EC 不匹配，已保留原记录。");
    }

    internal void VerifyBoost()
    {
        if (!CanBoost) throw new InvalidOperationException("当前固件配置不支持强冷。");
    }
}
