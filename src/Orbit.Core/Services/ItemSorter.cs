using Orbit.Core.Models;

namespace Orbit.Core.Services;

public static class ItemSorter
{
    public static IEnumerable<OrbitItem> Sort(IEnumerable<OrbitItem> items, SortMode mode) => mode switch
    {
        SortMode.Alphabetical => items.OrderBy(i => i.DisplayName, StringComparer.CurrentCultureIgnoreCase),
        SortMode.Category => items.OrderBy(i => i.Category ?? SmartOrganize.Categorize(i), StringComparer.Ordinal).ThenBy(i => i.DisplayName, StringComparer.CurrentCultureIgnoreCase),
        SortMode.RecentUse => items.OrderByDescending(i => i.LastUsedUtc ?? DateTimeOffset.MinValue).ThenByDescending(i => i.UseCount),
        SortMode.Kind => items.OrderBy(i => i.Kind).ThenBy(i => i.DisplayName, StringComparer.CurrentCultureIgnoreCase),
        _ => items,
    };
}
