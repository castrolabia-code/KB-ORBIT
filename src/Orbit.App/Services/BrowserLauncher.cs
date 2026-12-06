using System.Diagnostics;
using Microsoft.Win32;
using Orbit.Core.Localization;

namespace Orbit.App.Services;

/// <summary>
/// Opens the user's default web browser (as chosen in Windows settings), optionally in a private window.
/// The browser is found through the documented per-user URL association; nothing is installed or changed.
/// </summary>
public static class BrowserLauncher
{
    private static readonly (string Exe, string PrivateArg)[] PrivateArgs =
    [
        ("msedge.exe", "--inprivate"), ("chrome.exe", "--incognito"), ("brave.exe", "--incognito"),
        ("vivaldi.exe", "--incognito"), ("opera.exe", "--private"), ("firefox.exe", "-private-window"),
        ("librewolf.exe", "-private-window"), ("waterfox.exe", "-private-window"),
    ];

    /// <summary>Full path of the default browser's executable, or null when it cannot be determined.</summary>
    public static string? DefaultBrowserExe()
    {
        try
        {
            using var choice = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\https\UserChoice")
                ?? Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice");
            if (choice?.GetValue("ProgId") is not string progId || progId.Length == 0) return null;
            using var cmd = Registry.ClassesRoot.OpenSubKey(progId + @"\shell\open\command");
            return cmd?.GetValue(null) is string command ? ExeFromCommand(command) : null;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or IOException)
        {
            return null;
        }
    }

    /// <summary>Extracts the executable from a shell command line such as <c>"C:\x\chrome.exe" --single-argument %1</c>.</summary>
    public static string? ExeFromCommand(string command)
    {
        var c = command.Trim();
        string exe;
        if (c.StartsWith('"'))
        {
            var end = c.IndexOf('"', 1);
            if (end < 0) return null;
            exe = c[1..end];
        }
        else
        {
            var i = c.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            if (i < 0) return null;
            exe = c[..(i + 4)];
        }
        exe = Environment.ExpandEnvironmentVariables(exe);
        return exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(exe) ? exe : null;
    }

    public static string? PrivateArgument(string exePath) =>
        PrivateArgs.FirstOrDefault(p => string.Equals(Path.GetFileName(exePath), p.Exe, StringComparison.OrdinalIgnoreCase)).PrivateArg;

    public static void Open(bool privateWindow)
    {
        var exe = DefaultBrowserExe();
        try
        {
            if (exe is not null)
            {
                var psi = new ProcessStartInfo(exe) { UseShellExecute = true };
                if (privateWindow)
                {
                    var arg = PrivateArgument(exe);
                    if (arg is null) App.Instance.Toast(Loc.T("browser.noPrivate"));
                    else psi.Arguments = arg;
                }
                Process.Start(psi);
                return;
            }
            // Edge ships with Windows 10/11; its protocol is the safe fallback when no association is readable.
            Process.Start(new ProcessStartInfo("microsoft-edge:") { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException or FileNotFoundException)
        {
            Log.Warn("browser: " + ex.Message);
            App.Instance.Toast(Loc.T("browser.failed"));
        }
    }

    /// <summary>Normalises what the user typed into an http(s) URL; returns null if it is not one.</summary>
    public static Uri? NormalizeUrl(string text)
    {
        var t = text.Trim();
        if (t.Length == 0 || t.Contains(' ', StringComparison.Ordinal)) return null;
        if (!t.Contains("://", StringComparison.Ordinal)) t = "https://" + t;
        return Uri.TryCreate(t, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp) && u.Host.Contains('.', StringComparison.Ordinal) ? u : null;
    }

    public static void OpenUrl(Uri url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException)
        {
            Log.Warn("browser url: " + ex.Message);
            App.Instance.Toast(Loc.T("browser.failed"));
        }
    }
}
