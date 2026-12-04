using System.Globalization;
using System.Text.Json;

namespace Orbit.Core.Localization;

/// <summary>
/// String tables loaded from assets/i18n/&lt;lang&gt;.json (flat key → text). Spanish is the primary
/// language, English is complete, and new languages only need a new JSON file.
/// Missing keys fall back to English, then to the key itself (never crash).
/// </summary>
public static class Loc
{
    private static Dictionary<string, string> _current = new(StringComparer.Ordinal);
    private static Dictionary<string, string> _fallback = new(StringComparer.Ordinal);

    public static string Language { get; private set; } = "es";
    public static event Action? LanguageChanged;

    public static IReadOnlyList<(string Code, string Name)> Available { get; } = [("es", "Español"), ("en", "English")];

    public static void Load(string directory, string language)
    {
        _dir = directory;
        Language = Available.Any(a => a.Code == language) ? language : "es";
        _fallback = Read(Path.Combine(directory, "en.json"));
        _current = Language == "en" ? _fallback : Read(Path.Combine(directory, Language + ".json"));
        CultureInfo.DefaultThreadCurrentUICulture = new CultureInfo(Language == "en" ? "en-US" : "es-ES");
        LanguageChanged?.Invoke();
    }

    private static string? _dir;

    /// <summary>Switches language at runtime using the directory of the last <see cref="Load"/>.</summary>
    public static void SetLanguage(string language)
    {
        if (_dir is not null) Load(_dir, language);
    }

    public static Dictionary<string, string> Read(string file)
    {
        try
        {
            if (File.Exists(file) && new FileInfo(file).Length < 1_000_000)
            {
                return JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file)) ?? [];
            }
        }
        catch (JsonException) { }
        catch (IOException) { }
        return [];
    }

    public static bool Has(string key) => _current.ContainsKey(key) || _fallback.ContainsKey(key);

    public static string T(string key) =>
        _current.TryGetValue(key, out var v) ? v : _fallback.TryGetValue(key, out var f) ? f : key;

    public static string T(string key, params object[] args) =>
        string.Format(CultureInfo.CurrentCulture, T(key), args);
}
