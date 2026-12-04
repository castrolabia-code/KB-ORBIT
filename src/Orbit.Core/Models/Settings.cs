namespace Orbit.Core.Models;

public sealed class DockSettings
{
    public bool Enabled { get; set; } = true;
    public Edge Position { get; set; } = Edge.Bottom;
    public DockAlignment Alignment { get; set; } = DockAlignment.Center;
    public bool AutoHide { get; set; }
    public double IconSize { get; set; } = 40;
    public double Opacity { get; set; } = 0.92;
    /// <summary>"windows" | "orbit" | "mixed".</summary>
    public string IconStyle { get; set; } = "windows";
    public List<OrbitItem> Items { get; set; } = [];
}

public sealed class AppearanceSettings
{
    public string ThemeId { get; set; } = "orbital-titanium";
    public DepthLevel Depth { get; set; } = DepthLevel.Medium;
    public double Relief { get; set; } = 0.6;
    public double Shadow { get; set; } = 0.6;
    public double Lighting { get; set; } = 0.5;
    public double SurfaceOpacity { get; set; } = 0.86;
    public double Blur { get; set; } = 0.5;
    public double CornerRadius { get; set; } = 14;
    public double Intensity { get; set; } = 0.5;
    public string? AccentOverride { get; set; }
    public double IconSize { get; set; } = 36;
    public double IconSpacing { get; set; } = 10;
    public double AnimationSpeed { get; set; } = 1.0;
    public bool ReducedMotion { get; set; }
    public TabPlacement TabPlacement { get; set; } = TabPlacement.Top;
    public double TextScale { get; set; } = 1.0;
    public string FontFamily { get; set; } = "Segoe UI Variable Text, Segoe UI";
}

public sealed class SoundEventSetting
{
    public bool Enabled { get; set; } = true;
    public double Volume { get; set; } = 1.0;
}

public sealed class SoundSettings
{
    public bool Enabled { get; set; } = true;
    public string Collection { get; set; } = "hybrid";
    public double MasterVolume { get; set; } = 0.55;
    public bool HoverEnabled { get; set; } = true;
    public int HoverMinIntervalMs { get; set; } = 140;
    public Dictionary<string, SoundEventSetting> Events { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    /// <summary>Custom WAV overrides per event (validated before use).</summary>
    public Dictionary<string, string> CustomFiles { get; set; } = new(StringComparer.OrdinalIgnoreCase);
}

public sealed class PerformanceSettings
{
    public PerformanceMode Mode { get; set; } = PerformanceMode.Balanced;
    public bool AutoAdapt { get; set; }
}

public sealed class HotkeySettings
{
    public string Command { get; set; } = "Ctrl+Alt+Space";
    public string Ghost { get; set; } = "Ctrl+Alt+G";
    public string Studio { get; set; } = "Ctrl+Alt+O";
    public string Widgets { get; set; } = "Ctrl+Alt+W";
    public string EmergencyExit { get; set; } = "Ctrl+Alt+Shift+F12";
    public string NextSpace { get; set; } = "Ctrl+Alt+Right";
    public string PreviousSpace { get; set; } = "Ctrl+Alt+Left";
}

public sealed class GhostSettings
{
    public bool HidePanels { get; set; } = true;
    public bool HideTabs { get; set; } = true;
    public bool HideDock { get; set; }
    public bool HideWidgets { get; set; } = true;
    public bool DoubleClickToggle { get; set; } = true;
}

public sealed class StudioSilenceSettings
{
    public bool Enabled { get; set; } = true;
    /// <summary>Executable names (without path). A trailing '*' is a prefix match.</summary>
    public List<string> Executables { get; set; } =
    [
        "Reason.exe", "reaper.exe", "Ableton Live*", "Cubase*", "Studio One.exe",
        "FL64.exe", "FL.exe", "Audacity.exe"
    ];
}

public sealed class LayoutSettings
{
    public double GridSize { get; set; } = 16;
    public bool SnapToGrid { get; set; } = true;
    public bool Magnetic { get; set; } = true;
    public double MagnetThreshold { get; set; } = 10;
    public double Margin { get; set; } = 24;
    public bool PreventOverlap { get; set; }
    public bool LayoutLocked { get; set; }
}

public sealed class PrivacySettings
{
    public bool RecentHistoryEnabled { get; set; } = true;
    public bool SearchHistoryEnabled { get; set; }
    public int RecentHistoryLimit { get; set; } = 30;
}

public sealed class WidgetSettings
{
    public bool SidebarEnabled { get; set; } = true;
    public Edge SidebarEdge { get; set; } = Edge.Right;
    public bool Clock24h { get; set; } = true;
    public bool ClockAnalog { get; set; }
    public bool ShowSystemMonitor { get; set; } = true;
    public bool ShowNotes { get; set; } = true;
    public bool ShowCalendar { get; set; } = true;
    public bool ShowRecent { get; set; } = true;
    public bool ShowMedia { get; set; }
    public List<QuickNote> Notes { get; set; } = [];
    public List<CalendarEvent> Events { get; set; } = [];
}

public sealed class QuickNote
{
    public string Id { get; set; } = NewId.Create();
    public string Text { get; set; } = string.Empty;
    public string Color { get; set; } = "#79C9F2";
    public DateTimeOffset ModifiedUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class CalendarEvent
{
    public string Id { get; set; } = NewId.Create();
    public DateOnly Date { get; set; }
    public string Title { get; set; } = string.Empty;
    public string? Note { get; set; }
}

public sealed class LaunchStep
{
    public string Target { get; set; } = string.Empty;
    public string? Arguments { get; set; }
    public string? WorkingDirectory { get; set; }
    public int DelayMs { get; set; }
}

public sealed class LaunchGroup
{
    public string Id { get; set; } = NewId.Create();
    public string Name { get; set; } = "Launch group";
    public bool PreventDuplicates { get; set; } = true;
    public bool ConfirmBeforeLaunch { get; set; }
    public List<LaunchStep> Steps { get; set; } = [];
}

public sealed class RecentEntry
{
    public string Target { get; set; } = string.Empty;
    public string DisplayName { get; set; } = string.Empty;
    public ItemKind Kind { get; set; }
    public DateTimeOffset WhenUtc { get; set; }
}
