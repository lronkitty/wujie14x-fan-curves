using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using Microsoft.Win32;

namespace Mechrevo14x.CurveControl;

internal static class LoginTask
{
    private const string Prefix = "Mechrevo14x.CurveGui.Login-";
    private const string GuiName = "Mechrevo14x.CurveGui.exe";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string RunValue = "Mechrevo14x.CurveGui";
    internal static string InstallPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Wujie 14X Fan Curves");
    internal static bool Installed => string.Equals(Path.TrimEndingDirectorySeparator(AppContext.BaseDirectory),
        Path.Combine(InstallPath, "backend"), StringComparison.OrdinalIgnoreCase);

    internal static bool Configure(string operation, WindowsIdentity identity, bool elevated)
    {
        if (!Installed) throw new InvalidOperationException("Install the application in Program Files before configuring administrator startup.");
        string gui = Path.Combine(InstallPath, GuiName);
        string executable = Path.Combine(InstallPath, "Mechrevo14x.Login.exe");
        foreach (string path in new[] { InstallPath, AppContext.BaseDirectory, gui, executable })
            if ((File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0)
                throw new InvalidOperationException("The login task cannot run from a redirected application path.");

        string sid = identity.User?.Value ?? throw new InvalidOperationException("Could not identify the Windows account.");
        string name = Prefix + sid;
        dynamic service = Activator.CreateInstance(Type.GetTypeFromProgID("Schedule.Service", throwOnError: true)!)!;
        service.Connect();
        dynamic folder = service.GetFolder("\\");
        if (operation == "login-status") return Find(folder, name, executable);

        if (!elevated) throw new InvalidOperationException("Administrator access is required to configure the login task.");
        if (operation == "login-remove-all")
        {
            var names = new List<string>();
            foreach (dynamic task in folder.GetTasks(1))
            {
                string candidate = task.Name;
                if (candidate.StartsWith(Prefix, StringComparison.Ordinal) && Matches(task, executable)) names.Add(candidate);
            }
            foreach (string candidate in names) folder.DeleteTask(candidate, 0);
            return false;
        }

        using var current = Process.GetCurrentProcess();
        string user = SessionName(current.SessionId, 5);
        string domain = SessionName(current.SessionId, 7);
        var interactive = (SecurityIdentifier)new NTAccount(domain, user).Translate(typeof(SecurityIdentifier));
        if (interactive.Value != sid) throw new InvalidOperationException("Use the same administrator account as the signed-in Windows user.");

        if (operation == "login-disable")
        {
            if (Find(folder, name, executable)) folder.DeleteTask(name, 0);
            return false;
        }

        string state = Path.Combine(InstallPath, "state");
        Directory.CreateDirectory(state);
        if ((File.GetAttributes(state) & FileAttributes.ReparsePoint) != 0)
            throw new InvalidOperationException("The administrator login task requires a protected state directory.");
        string accountHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(identity.Name.ToLowerInvariant()))).ToLowerInvariant();
        string curve = Path.Combine(state, $"last-curve-{accountHash}.toml");
        using (var settings = Registry.CurrentUser.OpenSubKey(@"Software\Mechrevo14x\CurveGui"))
        {
            if (!File.Exists(curve) && settings?.GetValue("lastAppliedCurve") is string legacyCurve && legacyCurve.Length is > 0 and <= 65536)
                File.WriteAllText(curve, legacyCurve, new UTF8Encoding(false));
        }

        dynamic taskDefinition = service.NewTask(0);
        taskDefinition.RegistrationInfo.Description = "Restore Mechrevo stock fan control, then reapply the last verified curve.";
        taskDefinition.Principal.UserId = sid;
        taskDefinition.Principal.LogonType = 3; // InteractiveToken
        taskDefinition.Principal.RunLevel = 1; // Highest
        taskDefinition.Settings.ExecutionTimeLimit = "PT0S";
        taskDefinition.Settings.DisallowStartIfOnBatteries = false;
        taskDefinition.Settings.StopIfGoingOnBatteries = false;
        taskDefinition.Settings.MultipleInstances = 2; // IgnoreNew
        dynamic trigger = taskDefinition.Triggers.Create(9); // Logon
        trigger.UserId = sid;
        trigger.Delay = "PT30S";
        dynamic action = taskDefinition.Actions.Create(0); // Exec
        action.Path = executable;
        action.WorkingDirectory = InstallPath;
        folder.RegisterTaskDefinition(name, taskDefinition, 6, sid, null, 3, null); // CreateOrUpdate
        if (!Find(folder, name, executable)) throw new InvalidOperationException("Could not verify the Windows login task.");

        using var key = Registry.CurrentUser.OpenSubKey(RunKey, writable: true);
        if (key?.GetValue(RunValue) is string command)
        {
            string legacy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Wujie 14X Fan Curves", GuiName);
            foreach (string path in new[] { gui, legacy })
                if (new[] { $"\"{path}\" --autostart", $"{path} --autostart", $"\"{path}\" --autostart --resume-curve", $"{path} --autostart --resume-curve" }
                    .Contains(command, StringComparer.OrdinalIgnoreCase)) key.DeleteValue(RunValue, throwOnMissingValue: false);
        }
        return true;
    }

    private static bool Find(dynamic folder, string name, string executable)
    {
        try { return Matches(folder.GetTask(name), executable); }
        catch (COMException error) when (unchecked((uint)error.HResult) == 0x80070002) { return false; }
    }

    private static bool Matches(dynamic task, string executable)
    {
        dynamic actions = task.Definition.Actions;
        if ((int)actions.Count != 1) return false;
        dynamic action = actions.Item(1);
        return (int)action.Type == 0 && string.Equals((string)action.Path, executable, StringComparison.OrdinalIgnoreCase)
            && string.IsNullOrEmpty((string?)action.Arguments);
    }

    private static string SessionName(int session, int field)
    {
        if (!WTSQuerySessionInformationW(IntPtr.Zero, session, field, out IntPtr buffer, out _))
            throw new InvalidOperationException("Could not identify the interactive Windows session.");
        try { return Marshal.PtrToStringUni(buffer) ?? ""; }
        finally { WTSFreeMemory(buffer); }
    }

    [DllImport("wtsapi32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool WTSQuerySessionInformationW(IntPtr server, int session, int field, out IntPtr buffer, out int size);

    [DllImport("wtsapi32.dll")]
    private static extern void WTSFreeMemory(IntPtr buffer);
}
