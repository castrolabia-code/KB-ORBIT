using System.IO.Compression;

namespace Orbit.Core.Security;

/// <summary>Guards for anything that comes from outside: size limits, zip-slip, extension allow-lists.</summary>
public static class SafeImport
{
    public const long MaxImportBytes = 16 * 1024 * 1024;
    public const long MaxWavBytes = 4 * 1024 * 1024;

    /// <summary>Returns the full destination path or null when the entry would escape <paramref name="destinationRoot"/>.</summary>
    public static string? ResolveInside(string destinationRoot, string relativeEntry)
    {
        if (string.IsNullOrWhiteSpace(relativeEntry) || Path.IsPathRooted(relativeEntry) || relativeEntry.Contains(':'))
        {
            return null;
        }
        var root = Path.GetFullPath(destinationRoot);
        if (!root.EndsWith(Path.DirectorySeparatorChar))
        {
            root += Path.DirectorySeparatorChar;
        }
        var full = Path.GetFullPath(Path.Combine(root, relativeEntry));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    /// <summary>Extracts only allow-listed file types, rejecting traversal and oversized archives.</summary>
    public static IReadOnlyList<string> ExtractZip(string zipPath, string destinationRoot, ISet<string> allowedExtensions, long maxTotalBytes = MaxImportBytes, int maxEntries = 512)
    {
        var written = new List<string>();
        using var zip = ZipFile.OpenRead(zipPath);
        if (zip.Entries.Count > maxEntries)
        {
            throw new InvalidDataException("Too many entries.");
        }
        long total = 0;
        foreach (var e in zip.Entries)
        {
            if (string.IsNullOrEmpty(e.Name))
            {
                continue; // directory
            }
            if (!allowedExtensions.Contains(Path.GetExtension(e.Name)))
            {
                continue;
            }
            total += e.Length;
            if (total > maxTotalBytes || e.Length > maxTotalBytes)
            {
                throw new InvalidDataException("Archive too large.");
            }
            var dest = ResolveInside(destinationRoot, e.FullName) ?? throw new InvalidDataException("Unsafe path in archive: " + e.FullName);
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            e.ExtractToFile(dest, overwrite: true);
            written.Add(dest);
        }
        return written;
    }

    /// <summary>Minimal RIFF/WAVE header check for user-imported sounds (PCM 8/16/24-bit, ≤ 4 MB).</summary>
    public static bool LooksLikePcmWav(ReadOnlySpan<byte> data)
    {
        if (data.Length < 44 || data.Length > MaxWavBytes)
        {
            return false;
        }
        if (!data[..4].SequenceEqual("RIFF"u8) || !data.Slice(8, 4).SequenceEqual("WAVE"u8))
        {
            return false;
        }
        var pos = 12;
        while (pos + 8 <= data.Length)
        {
            var id = data.Slice(pos, 4);
            var size = BitConverter.ToInt32(data.Slice(pos + 4, 4));
            if (size < 0)
            {
                return false;
            }
            if (id.SequenceEqual("fmt "u8))
            {
                if (pos + 8 + 16 > data.Length) return false;
                var format = BitConverter.ToUInt16(data.Slice(pos + 8, 2));
                var channels = BitConverter.ToUInt16(data.Slice(pos + 10, 2));
                var bits = BitConverter.ToUInt16(data.Slice(pos + 22, 2));
                return format == 1 && channels is 1 or 2 && bits is 8 or 16 or 24;
            }
            pos += 8 + size + (size & 1);
        }
        return false;
    }
}
