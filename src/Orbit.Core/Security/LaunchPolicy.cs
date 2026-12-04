using Orbit.Core.Models;

namespace Orbit.Core.Security;

public enum LaunchDecision { Allow, RequiresConfirmation, Deny }

public sealed record LaunchVerdict(LaunchDecision Decision, string? Reason);

/// <summary>
/// Central policy deciding whether a stored reference may be opened.
/// ORBIT never builds command lines from strings: it opens a target via the shell with
/// separately validated arguments, and script-like targets need explicit user trust.
/// </summary>
public static class LaunchPolicy
{
    private static readonly HashSet<string> ScriptExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".bat", ".cmd", ".ps1", ".psm1", ".vbs", ".vbe", ".js", ".jse", ".wsf", ".wsh", ".hta",
        ".scr", ".pif", ".msi", ".msp", ".reg", ".com", ".cpl", ".jar", ".py", ".pyw",
    };

    private static readonly HashSet<string> UrlSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "http", "https", "mailto", "ms-settings",
    };

    public static bool IsScriptLike(string target) =>
        ScriptExtensions.Contains(Path.GetExtension(target.Trim().Trim('"')));

    public static LaunchVerdict Evaluate(OrbitItem item)
    {
        if (string.IsNullOrWhiteSpace(item.Target))
        {
            return new(LaunchDecision.Deny, "empty-target");
        }
        if (item.Target.IndexOfAny(['\0', '\r', '\n']) >= 0)
        {
            return new(LaunchDecision.Deny, "control-characters");
        }
        if (item.Arguments is not null && !ArgumentsAreSafe(item.Arguments))
        {
            return new(LaunchDecision.Deny, "unsafe-arguments");
        }

        switch (item.Kind)
        {
            case ItemKind.Url:
                return Uri.TryCreate(item.Target, UriKind.Absolute, out var uri) && UrlSchemes.Contains(uri.Scheme)
                    ? new(LaunchDecision.Allow, null)
                    : new(LaunchDecision.Deny, "url-scheme");
            case ItemKind.SystemTool:
                return SystemTools.IsKnown(item.Target)
                    ? new(LaunchDecision.Allow, null)
                    : new(LaunchDecision.Deny, "unknown-tool");
            case ItemKind.LaunchGroup:
                return new(LaunchDecision.Allow, null);
        }

        var path = item.Target.Trim().Trim('"');
        if (!Path.IsPathFullyQualified(path))
        {
            return new(LaunchDecision.Deny, "relative-path");
        }
        if (path.StartsWith(@"\\?\", StringComparison.Ordinal) || path.StartsWith(@"\\.\", StringComparison.Ordinal))
        {
            return new(LaunchDecision.Deny, "device-path");
        }
        if (IsScriptLike(path) && !item.TrustedByUser)
        {
            return new(LaunchDecision.RequiresConfirmation, "script");
        }
        if (path.StartsWith(@"\\", StringComparison.Ordinal) && !item.TrustedByUser)
        {
            return new(LaunchDecision.RequiresConfirmation, "network-path");
        }
        return new(LaunchDecision.Allow, null);
    }

    public static bool ArgumentsAreSafe(string args) =>
        args.Length <= 1024 && args.IndexOfAny(['\0', '\r', '\n', '|', '<', '>', '&', '^']) < 0;
}

/// <summary>The fixed whitelist of Windows destinations ORBIT can open by key.</summary>
public static class SystemTools
{
    public static readonly IReadOnlyDictionary<string, string> Map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["tool:settings"] = "ms-settings:",
        ["tool:display"] = "ms-settings:display",
        ["tool:sound"] = "ms-settings:sound",
        ["tool:personalization"] = "ms-settings:personalization",
        ["tool:apps"] = "ms-settings:appsfeatures",
        ["tool:taskmgr"] = "taskmgr.exe",
        ["tool:explorer"] = "explorer.exe",
        ["tool:calc"] = "calc.exe",
        ["tool:notepad"] = "notepad.exe",
        ["tool:controlpanel"] = "control.exe",
        ["tool:devicemanager"] = "devmgmt.msc",
        ["tool:snipping"] = "ms-screenclip:",
        ["folder:documents"] = "shell:Personal",
        ["folder:downloads"] = "shell:Downloads",
        ["folder:pictures"] = "shell:My Pictures",
        ["folder:music"] = "shell:My Music",
        ["folder:videos"] = "shell:My Video",
        ["folder:desktop"] = "shell:Desktop",
        ["folder:thispc"] = "shell:MyComputerFolder",
        ["folder:recycle"] = "shell:RecycleBinFolder",
    };

    public static bool IsKnown(string key) => Map.ContainsKey(key);
}
