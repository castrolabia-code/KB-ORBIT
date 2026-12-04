namespace Orbit.Core.Services;

/// <summary>Matches running process names against the Studio Silence list (case-insensitive, '*' suffix = prefix).</summary>
public static class ProcessNameMatcher
{
    public static bool Matches(string processName, IEnumerable<string> patterns)
    {
        var name = processName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? processName : processName + ".exe";
        foreach (var raw in patterns)
        {
            var p = raw.Trim();
            if (p.Length == 0) continue;
            if (p.EndsWith('*'))
            {
                if (name.StartsWith(p[..^1], StringComparison.OrdinalIgnoreCase)) return true;
            }
            else
            {
                var pe = p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? p : p + ".exe";
                if (string.Equals(name, pe, StringComparison.OrdinalIgnoreCase)) return true;
            }
        }
        return false;
    }
}
