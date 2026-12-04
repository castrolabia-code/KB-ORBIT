using System.Text.Json;
using Orbit.Core.Models;

namespace Orbit.Core.Services;

public static class ConfigCloner
{
    public static T DeepClone<T>(T value) =>
        JsonSerializer.Deserialize<T>(JsonSerializer.Serialize(value, OrbitJson.Options), OrbitJson.Options)!;

    public static OrbitConfig Clone(OrbitConfig c) => DeepClone(c);
}
