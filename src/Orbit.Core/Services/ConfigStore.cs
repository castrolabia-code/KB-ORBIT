using System.Text.Json;
using Orbit.Core.Models;

namespace Orbit.Core.Services;

public enum ConfigLoadSource { Primary, Backup, Defaults }

public sealed record ConfigLoadResult(OrbitConfig Config, ConfigLoadSource Source, string? Problem);

/// <summary>Loads, validates, migrates and atomically saves the configuration.</summary>
public sealed class ConfigStore
{
    public const long MaxConfigBytes = 8 * 1024 * 1024;
    private readonly string _path;
    private readonly IDefaultsProvider _defaults;
    private readonly object _gate = new();

    public ConfigStore(string path, IDefaultsProvider defaults)
    {
        _path = path;
        _defaults = defaults;
    }

    public string Path => _path;

    public ConfigLoadResult Load()
    {
        string? problem = null;
        if (File.Exists(_path))
        {
            if (TryRead(_path, out var cfg, out problem))
            {
                return new ConfigLoadResult(cfg!, ConfigLoadSource.Primary, null);
            }
            Quarantine(_path);
        }

        var bak = _path + ".bak";
        if (File.Exists(bak) && TryRead(bak, out var fromBak, out var bakProblem))
        {
            return new ConfigLoadResult(fromBak!, ConfigLoadSource.Backup, problem ?? bakProblem);
        }

        return new ConfigLoadResult(_defaults.CreateDefault(), ConfigLoadSource.Defaults, problem);
    }

    public void Save(OrbitConfig config)
    {
        ConfigValidator.Sanitize(config);
        var json = JsonSerializer.Serialize(config, OrbitJson.Options);
        lock (_gate)
        {
            AtomicFile.WriteAllText(_path, json);
        }
    }

    public static bool TryParse(string json, out OrbitConfig? config, out string? problem)
    {
        config = null;
        problem = null;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true, CommentHandling = JsonCommentHandling.Skip, MaxDepth = 32 });
            if (doc.RootElement.ValueKind != JsonValueKind.Object)
            {
                problem = "Configuration root must be an object.";
                return false;
            }
            var version = doc.RootElement.TryGetProperty("schemaVersion", out var v) && v.TryGetInt32(out var n) ? n : 0;
            if (version > OrbitConfig.CurrentSchemaVersion)
            {
                problem = $"Configuration schema {version} is newer than supported ({OrbitConfig.CurrentSchemaVersion}).";
                return false;
            }
            var migrated = ConfigMigrations.Migrate(doc.RootElement, version);
            config = migrated.Deserialize<OrbitConfig>(OrbitJson.Options);
            if (config is null)
            {
                problem = "Empty configuration.";
                return false;
            }
            ConfigValidator.Sanitize(config);
            return true;
        }
        catch (JsonException ex)
        {
            problem = "Invalid JSON: " + ex.Message;
            return false;
        }
    }

    private static bool TryRead(string path, out OrbitConfig? config, out string? problem)
    {
        config = null;
        try
        {
            var info = new FileInfo(path);
            if (info.Length > MaxConfigBytes)
            {
                problem = "Configuration file too large.";
                return false;
            }
            return TryParse(File.ReadAllText(path), out config, out problem);
        }
        catch (IOException ex)
        {
            problem = ex.Message;
            return false;
        }
        catch (UnauthorizedAccessException ex)
        {
            problem = ex.Message;
            return false;
        }
    }

    private static void Quarantine(string path)
    {
        try
        {
            File.Move(path, $"{path}.corrupt-{DateTime.UtcNow:yyyyMMddHHmmss}", overwrite: true);
        }
        catch (IOException)
        {
            // Best effort: leaving the corrupt file in place is harmless because we fall back.
        }
    }
}

public interface IDefaultsProvider
{
    OrbitConfig CreateDefault();
}
