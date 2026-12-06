namespace Orbit.Core.Models;

/// <summary>Root of the persisted, versioned configuration.</summary>
public sealed class OrbitConfig
{
    public const int CurrentSchemaVersion = 1;

    public int SchemaVersion { get; set; } = CurrentSchemaVersion;
    public string Language { get; set; } = "es";
    public bool FirstRunCompleted { get; set; }
    public string? ActiveSpaceId { get; set; }
    public List<OrbitSpace> Spaces { get; set; } = [];
    public DockSettings Dock { get; set; } = new();
    public AppearanceSettings Appearance { get; set; } = new();
    public SoundSettings Sound { get; set; } = new();
    public PerformanceSettings Performance { get; set; } = new();
    public HotkeySettings Hotkeys { get; set; } = new();
    public GhostSettings Ghost { get; set; } = new();
    public StudioSilenceSettings StudioSilence { get; set; } = new();
    public LayoutSettings Layout { get; set; } = new();
    public PrivacySettings Privacy { get; set; } = new();
    public WidgetSettings Widgets { get; set; } = new();
    public Orbit.Core.Music.MusicSettings Music { get; set; } = new();
    public List<LaunchGroup> LaunchGroups { get; set; } = [];
    public List<RecentEntry> Recent { get; set; } = [];
    public List<string> Favorites { get; set; } = [];
    public bool StartWithWindows { get; set; }

    public OrbitSpace? ActiveSpace =>
        Spaces.FirstOrDefault(s => s.Id == ActiveSpaceId) ?? Spaces.FirstOrDefault(s => !s.Hidden) ?? Spaces.FirstOrDefault();
}
