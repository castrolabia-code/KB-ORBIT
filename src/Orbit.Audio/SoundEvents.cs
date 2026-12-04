namespace Orbit.Audio;

public static class SoundEvents
{
    public const string Hover = "hover";
    public const string Confirm = "confirm";
    public const string TabOpen = "tab_open";
    public const string SpaceSwitch = "space_switch";
    public const string PanelOpen = "panel_open";
    public const string PanelClose = "panel_close";
    public const string WidgetExpand = "widget_expand";
    public const string WidgetCollapse = "widget_collapse";
    public const string Save = "save";
    public const string Lock = "lock";
    public const string Unlock = "unlock";
    public const string Error = "error";
    public const string Ghost = "ghost";
    public const string ThemeChange = "theme_change";
    public const string Startup = "startup";

    public static readonly string[] All =
    [
        Startup, SpaceSwitch, TabOpen, PanelOpen, PanelClose, WidgetExpand, WidgetCollapse,
        Confirm, Save, Lock, Unlock, Error, Ghost, ThemeChange, Hover,
    ];

    public static readonly string[] Collections = ["hybrid", "pneumatic", "spaceship", "magnetic", "digital"];
}
