using System.Text;

namespace Orbit.Core.Services;

/// <summary>
/// Crash-safe file writes: content goes to a temp file in the same directory,
/// is flushed to disk and then swapped in. The previous version is kept as .bak.
/// </summary>
public static class AtomicFile
{
    public static void WriteAllText(string path, string content, bool keepBackup = true)
    {
        var dir = Path.GetDirectoryName(Path.GetFullPath(path))!;
        Directory.CreateDirectory(dir);
        var tmp = Path.Combine(dir, $".{Path.GetFileName(path)}.{Environment.ProcessId}.tmp");
        var bytes = new UTF8Encoding(false).GetBytes(content);
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 4096, FileOptions.WriteThrough))
        {
            fs.Write(bytes);
            fs.Flush(true);
        }

        if (File.Exists(path))
        {
            var bak = path + ".bak";
            if (keepBackup)
            {
                File.Copy(path, bak, overwrite: true);
            }
        }
        File.Move(tmp, path, overwrite: true);
    }
}
