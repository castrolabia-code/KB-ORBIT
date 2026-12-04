using System.Text.Json;
using Orbit.Core.Models;

namespace Orbit.Core.Services;

public sealed class CapsuleInfo
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; set; }
    public bool Automatic { get; set; }
    public int SchemaVersion { get; set; }
}

internal sealed class CapsuleFile
{
    public string Format { get; set; } = TimeCapsule.FormatId;
    public CapsuleInfo Info { get; set; } = new();
    public JsonElement Config { get; set; }
}

/// <summary>
/// Configuration snapshots. A capsule is a single JSON file containing metadata and a full
/// configuration; it never contains user documents. Imports are size-limited and fully validated.
/// </summary>
public sealed class TimeCapsule
{
    public const string FormatId = "kb-orbit.capsule/1";
    public const string Extension = ".orbitcapsule";
    private readonly string _dir;

    public TimeCapsule(string directory)
    {
        _dir = directory;
        Directory.CreateDirectory(_dir);
    }

    public CapsuleInfo Create(OrbitConfig config, string name, bool automatic = false)
    {
        var info = new CapsuleInfo
        {
            Id = $"{DateTime.UtcNow:yyyyMMdd-HHmmss}-{NewId.Create()[..4]}",
            Name = string.IsNullOrWhiteSpace(name) ? "Capsule" : name.Trim()[..Math.Min(64, name.Trim().Length)],
            CreatedUtc = DateTimeOffset.UtcNow,
            Automatic = automatic,
            SchemaVersion = config.SchemaVersion,
        };
        var file = new CapsuleFile { Info = info, Config = JsonSerializer.SerializeToElement(config, OrbitJson.Options) };
        AtomicFile.WriteAllText(PathFor(info.Id), JsonSerializer.Serialize(file, OrbitJson.Options), keepBackup: false);
        return info;
    }

    public IReadOnlyList<CapsuleInfo> List()
    {
        var list = new List<CapsuleInfo>();
        foreach (var f in Directory.EnumerateFiles(_dir, "*" + Extension))
        {
            if (TryReadFile(f, out var cf, out _))
            {
                list.Add(cf!.Info);
            }
        }
        return list.OrderByDescending(c => c.CreatedUtc).ToList();
    }

    public OrbitConfig Restore(string id)
    {
        if (!TryReadFile(PathFor(id), out var cf, out var problem) || !ConfigStore.TryParse(cf!.Config.GetRawText(), out var cfg, out problem))
        {
            throw new InvalidDataException(problem ?? "Invalid capsule.");
        }
        return cfg!;
    }

    public void Rename(string id, string newName)
    {
        var path = PathFor(id);
        if (!TryReadFile(path, out var cf, out var problem))
        {
            throw new InvalidDataException(problem);
        }
        cf!.Info.Name = newName.Trim();
        AtomicFile.WriteAllText(path, JsonSerializer.Serialize(cf, OrbitJson.Options), keepBackup: false);
    }

    public void Delete(string id)
    {
        var p = PathFor(id);
        if (File.Exists(p)) File.Delete(p);
    }

    public void Export(string id, string destination) => File.Copy(PathFor(id), destination, overwrite: true);

    /// <summary>Validates an external capsule and stores a copy with a fresh id.</summary>
    public CapsuleInfo Import(string sourcePath)
    {
        if (!TryReadFile(sourcePath, out var cf, out var problem) || !ConfigStore.TryParse(cf!.Config.GetRawText(), out var cfg, out problem))
        {
            throw new InvalidDataException(problem ?? "Invalid capsule.");
        }
        return Create(cfg!, cf.Info.Name + " (import)");
    }

    /// <summary>Keeps at most <paramref name="keep"/> automatic capsules.</summary>
    public void PruneAutomatic(int keep)
    {
        foreach (var old in List().Where(c => c.Automatic).Skip(keep))
        {
            Delete(old.Id);
        }
    }

    private string PathFor(string id)
    {
        if (id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || id.Contains("..", StringComparison.Ordinal))
        {
            throw new ArgumentException("Invalid capsule id.", nameof(id));
        }
        return Path.Combine(_dir, id + Extension);
    }

    private static bool TryReadFile(string path, out CapsuleFile? file, out string? problem)
    {
        file = null;
        problem = null;
        try
        {
            if (!File.Exists(path)) { problem = "Not found."; return false; }
            if (new FileInfo(path).Length > ConfigStore.MaxConfigBytes) { problem = "Capsule too large."; return false; }
            file = JsonSerializer.Deserialize<CapsuleFile>(File.ReadAllText(path), OrbitJson.Options);
            if (file is null || file.Format != FormatId || file.Config.ValueKind != JsonValueKind.Object)
            {
                problem = "Unrecognised capsule format.";
                file = null;
                return false;
            }
            return true;
        }
        catch (JsonException ex) { problem = ex.Message; return false; }
        catch (IOException ex) { problem = ex.Message; return false; }
    }
}
