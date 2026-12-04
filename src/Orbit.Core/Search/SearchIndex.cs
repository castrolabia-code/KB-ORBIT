using Orbit.Core.Models;

namespace Orbit.Core.Search;

public enum SearchCategory { Application, Folder, Document, Shortcut, Space, Setting, Action, SystemTool, Recent }

public sealed record SearchEntry(
    string Title,
    string? Subtitle,
    SearchCategory Category,
    string Target,
    ItemKind Kind,
    string? Glyph = null,
    string[]? Keywords = null);

public sealed record SearchResult(SearchEntry Entry, double Score);

/// <summary>
/// In-memory index fed by providers (Start Menu shortcuts, ORBIT items, settings...).
/// It never crawls disks: providers supply bounded lists.
/// </summary>
public sealed class SearchIndex
{
    private readonly List<SearchEntry> _entries = [];
    private readonly object _gate = new();

    public int Count { get { lock (_gate) return _entries.Count; } }

    public void Replace(SearchCategory category, IEnumerable<SearchEntry> entries)
    {
        lock (_gate)
        {
            _entries.RemoveAll(e => e.Category == category);
            _entries.AddRange(entries.Take(20000));
        }
    }

    public IReadOnlyList<SearchResult> Query(string query, int max = 12, ISet<string>? favorites = null)
    {
        if (string.IsNullOrWhiteSpace(query))
        {
            return [];
        }
        List<SearchEntry> snapshot;
        lock (_gate) snapshot = [.. _entries];

        var results = new List<SearchResult>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var e in snapshot)
        {
            var s = FuzzyMatcher.Score(query, e.Title);
            if (e.Keywords is { Length: > 0 })
            {
                foreach (var k in e.Keywords)
                {
                    s = Math.Max(s, FuzzyMatcher.Score(query, k) * 0.9);
                }
            }
            if (s <= 0)
            {
                continue;
            }
            if (favorites?.Contains(e.Target) == true) s += 120;
            if (e.Category is SearchCategory.Application) s += 15;
            if (seen.Add(e.Category + "|" + e.Target))
            {
                results.Add(new SearchResult(e, s));
            }
        }
        return results.OrderByDescending(r => r.Score).ThenBy(r => r.Entry.Title, StringComparer.CurrentCultureIgnoreCase).Take(max).ToList();
    }
}
