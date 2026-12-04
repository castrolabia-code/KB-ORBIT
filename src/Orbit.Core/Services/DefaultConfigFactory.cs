using Orbit.Core.Models;

namespace Orbit.Core.Services;

/// <summary>Builds the out-of-the-box layout: eight example spaces, one tidy panel each, system tools in the dock.</summary>
public sealed class DefaultConfigFactory : IDefaultsProvider
{
    private readonly string _language;

    public DefaultConfigFactory(string language = "es") => _language = language == "en" ? "en" : "es";

    public OrbitConfig CreateDefault()
    {
        var en = _language == "en";
        string L(string es, string e) => en ? e : es;

        var c = new OrbitConfig { Language = _language };
        (string es, string e, string glyph)[] spaces =
        [
            ("Inicio", "Home", ""),
            ("Trabajo", "Work", ""),
            ("Estudio musical", "Music studio", ""),
            ("Multimedia", "Media", ""),
            ("Desarrollo", "Development", ""),
            ("Juegos", "Games", ""),
            ("Herramientas", "Tools", ""),
            ("Personal", "Personal", ""),
        ];
        foreach (var (es, e, glyph) in spaces)
        {
            c.Spaces.Add(new OrbitSpace { Name = en ? e : es, Glyph = glyph });
        }

        var home = c.Spaces[0];
        home.Panels.Add(new OrbitPanel
        {
            Title = L("Accesos rápidos", "Quick access"),
            Glyph = "",
            X = 64, Y = 112, Width = 392, Height = 236,
            Items =
            [
                SystemTool("folder:documents", L("Documentos", "Documents"), ""),
                SystemTool("folder:downloads", L("Descargas", "Downloads"), ""),
                SystemTool("folder:pictures", L("Imágenes", "Pictures"), ""),
                SystemTool("folder:music", L("Música", "Music"), ""),
                SystemTool("folder:desktop", L("Escritorio", "Desktop"), ""),
                SystemTool("folder:thispc", L("Este equipo", "This PC"), ""),
            ],
        });
        home.Panels.Add(new OrbitPanel
        {
            Title = L("Sistema", "System"),
            Glyph = "",
            X = 480, Y = 112, Width = 300, Height = 236,
            Items =
            [
                SystemTool("tool:settings", L("Configuración", "Settings"), ""),
                SystemTool("tool:taskmgr", L("Administrador de tareas", "Task Manager"), ""),
                SystemTool("tool:explorer", L("Explorador", "Explorer"), ""),
                SystemTool("tool:calc", L("Calculadora", "Calculator"), ""),
            ],
        });

        c.Dock.Items =
        [
            SystemTool("tool:explorer", L("Explorador", "Explorer"), ""),
            SystemTool("folder:documents", L("Documentos", "Documents"), ""),
            SystemTool("folder:downloads", L("Descargas", "Downloads"), ""),
            SystemTool("tool:settings", L("Configuración", "Settings"), ""),
        ];

        c.LaunchGroups.Add(new LaunchGroup
        {
            Name = L("Estudio musical", "Music studio"),
            Steps = [new LaunchStep { Target = "folder:music" }],
        });

        c.ActiveSpaceId = home.Id;
        ConfigValidator.Sanitize(c);
        return c;
    }

    private static OrbitItem SystemTool(string key, string name, string glyph) =>
        new() { Kind = ItemKind.SystemTool, Target = key, DisplayName = name, Glyph = glyph };
}
