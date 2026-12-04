using System.Text.Json;
using System.Text.Json.Nodes;
using Orbit.Core.Models;

namespace Orbit.Core.Services;

/// <summary>
/// Forward-only schema migrations. Each step transforms the JSON tree from version N to N+1.
/// Version 0 means "unversioned" (pre-release files) and is upgraded to 1.
/// </summary>
public static class ConfigMigrations
{
    private static readonly Dictionary<int, Action<JsonObject>> Steps = new()
    {
        [0] = root =>
        {
            // Pre-release builds stored the theme at the root as "theme".
            if (root["theme"] is JsonNode theme)
            {
                var appearance = root["appearance"] as JsonObject ?? new JsonObject();
                appearance["themeId"] ??= theme.DeepClone();
                root["appearance"] = appearance;
                root.Remove("theme");
            }
        },
    };

    public static JsonElement Migrate(JsonElement element, int fromVersion)
    {
        if (fromVersion >= OrbitConfig.CurrentSchemaVersion)
        {
            return element;
        }
        var node = JsonNode.Parse(element.GetRawText()) as JsonObject ?? new JsonObject();
        for (var v = fromVersion; v < OrbitConfig.CurrentSchemaVersion; v++)
        {
            if (Steps.TryGetValue(v, out var step))
            {
                step(node);
            }
        }
        node["schemaVersion"] = OrbitConfig.CurrentSchemaVersion;
        return JsonDocument.Parse(node.ToJsonString()).RootElement.Clone();
    }
}
