using Microsoft.Win32;

namespace Tin.Services;

/// <summary>"Start Tin when I sign in", stored in the per-user Run key. No administrator rights needed.</summary>
internal static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string BackgroundArgument = "--background";

    public static bool IsEnabled
    {
        get
        {
            using var key = Registry.CurrentUser.OpenSubKey(RunKey);
            return key?.GetValue(AppInfo.Name) is string;
        }
        set
        {
            using var key = Registry.CurrentUser.CreateSubKey(RunKey);
            if (value) key.SetValue(AppInfo.Name, $"\"{AppInfo.ExecutablePath}\" {BackgroundArgument}");
            else key.DeleteValue(AppInfo.Name, throwOnMissingValue: false);
        }
    }
}
