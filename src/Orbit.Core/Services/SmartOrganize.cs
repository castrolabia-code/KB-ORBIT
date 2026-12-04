using Orbit.Core.Models;

namespace Orbit.Core.Services;

public sealed record OrganizeSuggestion(OrbitItem Item, string Category);

/// <summary>Local, rule-based categorisation of shortcuts. No network, no AI service.</summary>
public static class SmartOrganize
{
    public static readonly string[] Categories =
        ["Audio", "Design", "Productivity", "Development", "Internet", "Multimedia", "Games", "System", "Documents", "Folders", "Other"];

    private static readonly (string Category, string[] Keywords)[] Rules =
    [
        ("Audio", ["reason", "reaper", "ableton", "cubase", "studio one", "fl studio", "fl64", "audacity", "bitwig", "pro tools", "logic", "kontakt", "serum", "midi", "audio", "asio", "izotope", "waves", "native instruments", "spitfire", "vst"]),
        ("Design", ["photoshop", "illustrator", "figma", "gimp", "inkscape", "affinity", "blender", "krita", "coreldraw", "paint.net", "sketchup", "autocad", "fusion 360", "canva", "lightroom"]),
        ("Development", ["visual studio", "code", "rider", "intellij", "pycharm", "git", "terminal", "powershell", "docker", "postman", "node", "python", "android studio", "unity hub", "sql", "wsl", "notepad++"]),
        ("Internet", ["chrome", "firefox", "edge", "opera", "brave", "vivaldi", "thunderbird", "outlook", "discord", "slack", "teams", "zoom", "telegram", "whatsapp", "skype", "filezilla"]),
        ("Multimedia", ["vlc", "spotify", "media player", "obs", "premiere", "davinci", "resolve", "handbrake", "mpc", "itunes", "netflix", "kodi", "plex", "audition", "after effects", "photos"]),
        ("Games", ["steam", "epic games", "gog", "battle.net", "ubisoft", "ea app", "origin", "riot", "xbox", "minecraft", "launcher", "game"]),
        ("Productivity", ["word", "excel", "powerpoint", "onenote", "office", "libreoffice", "notion", "obsidian", "evernote", "acrobat", "pdf", "calendar", "todo", "trello", "writer", "calc"]),
        ("System", ["control panel", "settings", "task manager", "device manager", "cmd", "registry", "disk", "defender", "uninstall", "driver", "nvidia", "amd software", "radeon", "intel", "realtek", "ccleaner", "7-zip", "winrar"]),
    ];

    private static readonly HashSet<string> DocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx", ".pdf", ".txt", ".md", ".odt", ".ods", ".rtf", ".csv",
    };

    public static string Categorize(OrbitItem item)
    {
        if (item.Kind == ItemKind.Folder) return "Folders";
        if (item.Kind == ItemKind.Url) return "Internet";
        if (item.Kind == ItemKind.SystemTool) return "System";
        if (item.Kind == ItemKind.File && DocumentExtensions.Contains(Path.GetExtension(item.Target))) return "Documents";

        var hay = (item.DisplayName + " " + Path.GetFileNameWithoutExtension(item.Target)).ToLowerInvariant();
        foreach (var (category, keywords) in Rules)
        {
            if (keywords.Any(k => ContainsWord(hay, k)))
            {
                return category;
            }
        }
        if (DocumentExtensions.Contains(Path.GetExtension(item.Target))) return "Documents";
        return "Other";
    }

    private static bool ContainsWord(string hay, string keyword)
    {
        var idx = hay.IndexOf(keyword, StringComparison.Ordinal);
        while (idx >= 0)
        {
            var beforeOk = idx == 0 || !char.IsLetterOrDigit(hay[idx - 1]);
            var end = idx + keyword.Length;
            var afterOk = end >= hay.Length || !char.IsLetter(hay[end]);
            if (beforeOk && afterOk) return true;
            idx = hay.IndexOf(keyword, idx + 1, StringComparison.Ordinal);
        }
        return false;
    }

    public static IReadOnlyList<OrganizeSuggestion> Suggest(IEnumerable<OrbitItem> items) =>
        items.Select(i => new OrganizeSuggestion(i, Categorize(i))).ToList();

    /// <summary>Builds one panel per non-empty category, laid out on a grid. Items are references only.</summary>
    public static List<OrbitPanel> BuildPanels(IEnumerable<OrganizeSuggestion> accepted, Func<string, string> localize, double startX = 64, double startY = 112)
    {
        var panels = new List<OrbitPanel>();
        var x = startX;
        var y = startY;
        foreach (var group in accepted.GroupBy(s => s.Category).OrderBy(g => Array.IndexOf(Categories, g.Key)))
        {
            var p = new OrbitPanel
            {
                Title = localize(group.Key),
                X = x, Y = y, Width = 340, Height = 220,
                Sort = SortMode.Alphabetical,
                Items = group.Select(g => { g.Item.Category = group.Key; return g.Item; }).ToList(),
            };
            panels.Add(p);
            x += 364;
            if (x > 1500) { x = startX; y += 244; }
        }
        return panels;
    }
}
