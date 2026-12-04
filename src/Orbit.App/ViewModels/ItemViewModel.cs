using System.Windows.Media;
using Orbit.Core.Models;
using Orbit.Windows;

namespace Orbit.App.ViewModels;

public sealed class ItemViewModel : Observable
{
    private ImageSource? _icon;
    private bool _iconLoaded;

    public ItemViewModel(OrbitItem model, bool preferGlyph = false)
    {
        Model = model;
        PreferGlyph = preferGlyph;
    }

    public OrbitItem Model { get; }
    public bool PreferGlyph { get; }
    public string Name => Model.DisplayName;
    public string Tooltip => Model.Kind == ItemKind.SystemTool ? Model.DisplayName : $"{Model.DisplayName}\n{Model.Target}";

    public string Glyph => Model.Glyph ?? Model.Kind switch
    {
        ItemKind.Folder => "",
        ItemKind.Url => "",
        ItemKind.LaunchGroup => "",
        ItemKind.File => "",
        _ => "",
    };

    /// <summary>True when the item should render with a shell icon instead of an ORBIT glyph.</summary>
    public bool UsesImage => !PreferGlyph && Icon is not null;

    public ImageSource? Icon
    {
        get
        {
            if (!_iconLoaded)
            {
                _iconLoaded = true;
                if (Model.IconPath is { Length: > 0 } custom)
                {
                    _icon = IconProvider.Get(custom, large: true);
                }
                else if (Model.Kind is not (ItemKind.SystemTool or ItemKind.LaunchGroup or ItemKind.Url) && !IsNetworkPath)
                {
                    _icon = IconProvider.Get(Model.Target, large: false);
                }
            }
            return _icon;
        }
    }

    private bool IsNetworkPath => Model.Target.StartsWith(@"\\", StringComparison.Ordinal);

    /// <summary>Missing targets are flagged (never removed automatically). Network paths are not probed to avoid UI stalls.</summary>
    public bool IsMissing =>
        Model.Kind is ItemKind.Application or ItemKind.File or ItemKind.Shortcut or ItemKind.Folder
        && !IsNetworkPath
        && !(File.Exists(Model.Target) || Directory.Exists(Model.Target));

    public void Refresh()
    {
        _iconLoaded = false;
        Raise(nameof(Icon));
        Raise(nameof(UsesImage));
        Raise(nameof(Name));
        Raise(nameof(Tooltip));
        Raise(nameof(IsMissing));
    }
}
