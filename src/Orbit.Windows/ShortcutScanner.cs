using Orbit.Core.Models;
using Orbit.Core.Search;

namespace Orbit.Windows;

/// <summary>
/// Bounded enumeration of Start Menu and Desktop shortcuts. No recursive disk scans:
/// only the well-known shell folders are read, with depth and count limits.
/// </summary>
public static class ShortcutScanner
{
    private static readonly string[] Extensions = [".lnk", ".url", ".appref-ms"];
    private static readonly string[] SkipWords = ["uninstall", "desinstalar", "readme", "léame", "help", "ayuda", "website", "release notes"];

    public static IEnumerable<string> StartMenuRoots() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.CommonStartMenu),
        Environment.GetFolderPath(Environment.SpecialFolder.StartMenu),
    ];

    public static IEnumerable<string> DesktopRoots() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory),
        Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory),
    ];

    public static List<SearchEntry> ScanStartMenu(int max = 4000)
    {
        var result = new List<SearchEntry>();
        foreach (var root in StartMenuRoots().Where(Directory.Exists))
        {
            foreach (var f in Enumerate(root, 6, max - result.Count))
            {
                var name = Path.GetFileNameWithoutExtension(f);
                if (SkipWords.Any(w => name.Contains(w, StringComparison.OrdinalIgnoreCase)))
                {
                    continue;
                }
                var folder = Path.GetFileName(Path.GetDirectoryName(f));
                result.Add(new SearchEntry(name, folder, SearchCategory.Application, f, ItemKind.Shortcut));
            }
        }
        return result;
    }

    /// <summary>Items currently on the desktop (shortcuts, files and folders) as references, for Smart Organize.</summary>
    public static List<OrbitItem> ScanDesktop(int max = 500)
    {
        var items = new List<OrbitItem>();
        foreach (var root in DesktopRoots().Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                foreach (var entry in Directory.EnumerateFileSystemEntries(root))
                {
                    if (items.Count >= max) return items;
                    var name = Path.GetFileName(entry);
                    if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase) || name.StartsWith('.'))
                    {
                        continue;
                    }
                    var attrs = File.GetAttributes(entry);
                    if (attrs.HasFlag(FileAttributes.Hidden) || attrs.HasFlag(FileAttributes.System))
                    {
                        continue;
                    }
                    items.Add(ShellLauncher.ItemFromTarget(entry));
                }
            }
            catch (UnauthorizedAccessException) { }
            catch (IOException) { }
        }
        return items;
    }

    private static IEnumerable<string> Enumerate(string root, int depth, int max)
    {
        var stack = new Stack<(string Dir, int Depth)>();
        stack.Push((root, 0));
        var count = 0;
        while (stack.Count > 0 && count < max)
        {
            var (dir, d) = stack.Pop();
            string[] files, dirs;
            try
            {
                files = Directory.GetFiles(dir);
                dirs = d < depth ? Directory.GetDirectories(dir) : [];
            }
            catch (UnauthorizedAccessException) { continue; }
            catch (IOException) { continue; }
            foreach (var f in files)
            {
                if (Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                {
                    count++;
                    yield return f;
                    if (count >= max) yield break;
                }
            }
            foreach (var sub in dirs) stack.Push((sub, d + 1));
        }
    }
}
