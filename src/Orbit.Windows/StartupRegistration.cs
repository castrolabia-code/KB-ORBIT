using Microsoft.Win32;

namespace Orbit.Windows;

/// <summary>
/// Optional "start with Windows" via the per-user Run key: visible in Task Manager › Startup apps,
/// removable by the user at any time, and removed by the uninstaller.
/// </summary>
public static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "KB-ORBIT";

    public static bool IsEnabled()
    {
        using var k = Registry.CurrentUser.OpenSubKey(RunKey);
        return k?.GetValue(ValueName) is string;
    }

    public static void Set(bool enabled, string exePath)
    {
        using var k = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
        {
            k.SetValue(ValueName, $"\"{exePath}\" --autostart");
        }
        else if (k.GetValue(ValueName) is not null)
        {
            k.DeleteValue(ValueName);
        }
    }
}
