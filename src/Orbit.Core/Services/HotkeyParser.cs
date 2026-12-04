namespace Orbit.Core.Services;

[Flags]
public enum HotkeyModifiers { None = 0, Alt = 1, Ctrl = 2, Shift = 4, Win = 8 }

public readonly record struct HotkeyGesture(HotkeyModifiers Modifiers, string Key)
{
    public override string ToString()
    {
        var parts = new List<string>();
        if (Modifiers.HasFlag(HotkeyModifiers.Ctrl)) parts.Add("Ctrl");
        if (Modifiers.HasFlag(HotkeyModifiers.Alt)) parts.Add("Alt");
        if (Modifiers.HasFlag(HotkeyModifiers.Shift)) parts.Add("Shift");
        if (Modifiers.HasFlag(HotkeyModifiers.Win)) parts.Add("Win");
        parts.Add(Key);
        return string.Join('+', parts);
    }
}

public static class HotkeyParser
{
    public static bool TryParse(string? text, out HotkeyGesture gesture)
    {
        gesture = default;
        if (string.IsNullOrWhiteSpace(text)) return false;
        var mods = HotkeyModifiers.None;
        string? key = null;
        foreach (var raw in text.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            switch (raw.ToLowerInvariant())
            {
                case "ctrl" or "control": mods |= HotkeyModifiers.Ctrl; break;
                case "alt": mods |= HotkeyModifiers.Alt; break;
                case "shift": mods |= HotkeyModifiers.Shift; break;
                case "win" or "windows": mods |= HotkeyModifiers.Win; break;
                default:
                    if (key is not null) return false;
                    key = raw;
                    break;
            }
        }
        // A global hotkey must have at least one modifier to avoid stealing normal typing.
        if (key is null || mods == HotkeyModifiers.None) return false;
        gesture = new HotkeyGesture(mods, key);
        return true;
    }

    /// <summary>Returns names of settings that share the same gesture.</summary>
    public static IReadOnlyList<(string A, string B)> FindConflicts(IReadOnlyDictionary<string, string> bindings)
    {
        var parsed = bindings
            .Select(kv => (kv.Key, Ok: TryParse(kv.Value, out var g), G: g))
            .Where(x => x.Ok)
            .ToList();
        var conflicts = new List<(string, string)>();
        for (var i = 0; i < parsed.Count; i++)
            for (var j = i + 1; j < parsed.Count; j++)
                if (parsed[i].G.Modifiers == parsed[j].G.Modifiers && string.Equals(parsed[i].G.Key, parsed[j].G.Key, StringComparison.OrdinalIgnoreCase))
                    conflicts.Add((parsed[i].Key, parsed[j].Key));
        return conflicts;
    }
}
