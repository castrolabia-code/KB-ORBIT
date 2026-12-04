namespace Orbit.Core.Services;

/// <summary>
/// Resolves where ORBIT keeps its data. Installed builds use %LOCALAPPDATA%\CastroLabs\KB-ORBIT;
/// portable builds (a file named "portable.flag" next to the executable) use .\OrbitData.
/// </summary>
public sealed class StoragePaths
{
    public string Root { get; }
    public bool IsPortable { get; }
    public string ConfigFile => Path.Combine(Root, "orbit.config.json");
    public string CapsulesDir => Path.Combine(Root, "capsules");
    public string LogsDir => Path.Combine(Root, "logs");
    public string CustomSoundsDir => Path.Combine(Root, "sounds");
    public string ThemesDir => Path.Combine(Root, "themes");
    public string SessionMarker => Path.Combine(Root, "session.lock");

    public StoragePaths(string root, bool portable)
    {
        Root = root;
        IsPortable = portable;
    }

    public static StoragePaths Resolve(string appBaseDirectory)
    {
        var flag = Path.Combine(appBaseDirectory, "portable.flag");
        if (File.Exists(flag))
        {
            return new StoragePaths(Path.Combine(appBaseDirectory, "OrbitData"), true);
        }
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return new StoragePaths(Path.Combine(local, "CastroLabs", "KB-ORBIT"), false);
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(Root);
        Directory.CreateDirectory(CapsulesDir);
        Directory.CreateDirectory(LogsDir);
        Directory.CreateDirectory(CustomSoundsDir);
        Directory.CreateDirectory(ThemesDir);
    }
}
