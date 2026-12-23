using Microsoft.Win32;

namespace DesktopZones;

/// <summary>Starts the app, borders only, when the current user signs in.</summary>
internal static class Autostart
{
    private const string Name = "DesktopZones";
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

    // Task Manager and Windows Settings keep their own on/off switch here. Undocumented: an odd first byte means off.
    private const string ApprovedKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    private static string Command => $"\"{Environment.ProcessPath}\" --background";

    public static bool Enabled
    {
        get
        {
            using var run = Registry.CurrentUser.OpenSubKey(RunKey);
            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey);
            var switchedOff = approved?.GetValue(Name) is byte[] { Length: > 0 } state && (state[0] & 1) != 0;
            return !switchedOff && string.Equals(run?.GetValue(Name) as string, Command, StringComparison.OrdinalIgnoreCase);
        }
        set
        {
            using var run = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value)
                run.SetValue(Name, Command);
            else
                run.DeleteValue(Name, throwOnMissingValue: false);

            using var approved = Registry.CurrentUser.OpenSubKey(ApprovedKey, writable: true);
            approved?.DeleteValue(Name, throwOnMissingValue: false);
        }
    }
}
