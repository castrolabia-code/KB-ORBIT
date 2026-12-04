using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Orbit.App.Services;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Search;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

/// <summary>ORBIT Command: keyboard-first launcher and search across apps, ORBIT objects, settings and actions.</summary>
public sealed class CommandWindow : Window
{
    private readonly OrbitHost _host;
    private readonly TextBox _query = new() { FontSize = 20, Padding = new Thickness(4, 6, 4, 6), BorderThickness = new Thickness(0), Background = Brushes.Transparent };
    private readonly ListBox _results = new() { MaxHeight = 440 };
    private readonly TextBlock _hint;
    private bool _closing;

    public CommandWindow(OrbitHost host)
    {
        _host = host;
        Style = UiFactory.S("Orbit.Window");
        ResizeMode = ResizeMode.NoResize;
        Width = 720;
        SizeToContent = SizeToContent.Height;
        Topmost = true;
        ShowInTaskbar = false;
        WindowStartupLocation = WindowStartupLocation.Manual;
        Title = "ORBIT Command";
        AutomationProperties.SetName(this, "ORBIT Command");

        var root = new DockPanel { Margin = new Thickness(18, 14, 18, 14) };
        var bar = new DockPanel();
        var icon = UiFactory.Glyph(Glyphs.Search, 18, "Orbit.Brush.Accent");
        icon.Margin = new Thickness(4, 0, 12, 0);
        DockPanel.SetDock(icon, Dock.Left);
        bar.Children.Add(icon);
        var esc = new Border { Style = UiFactory.S("Orbit.Chip"), Child = new TextBlock { Text = "Esc", FontSize = 11 } };
        esc.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Hover");
        DockPanel.SetDock(esc, Dock.Right);
        bar.Children.Add(esc);
        _query.FocusVisualStyle = null;
        _query.Template = PlainTextBoxTemplate();
        AutomationProperties.SetName(_query, Loc.T("command.placeholder"));
        bar.Children.Add(_query);
        var placeholder = UiFactory.Text(Loc.T("command.placeholder"), "Orbit.Text.Secondary", 20);
        placeholder.IsHitTestVisible = false;
        placeholder.Margin = new Thickness(36, 0, 0, 0);
        placeholder.VerticalAlignment = VerticalAlignment.Center;
        var barGrid = new Grid();
        barGrid.Children.Add(bar);
        barGrid.Children.Add(placeholder);
        _query.TextChanged += (_, _) => { placeholder.Visibility = _query.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; Refresh(); };
        DockPanel.SetDock(barGrid, Dock.Top);
        root.Children.Add(barGrid);

        var div = UiFactory.Divider();
        div.Margin = new Thickness(-18, 12, -18, 8);
        DockPanel.SetDock(div, Dock.Top);
        root.Children.Add(div);

        _hint = UiFactory.Text(Loc.T("command.hint"), "Orbit.Text.Caption");
        _hint.Margin = new Thickness(6, 8, 0, 0);
        DockPanel.SetDock(_hint, Dock.Bottom);
        root.Children.Add(_hint);

        _results.ItemTemplate = null;
        _results.MouseDoubleClick += (_, _) => Execute(Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
        _results.PreviewMouseLeftButtonUp += (_, e) => { if (e.ClickCount == 1 && _results.SelectedItem is not null && e.OriginalSource is not ScrollViewer) Execute(false); };
        VirtualizingPanel.SetIsVirtualizing(_results, true);
        root.Children.Add(_results);

        Content = new ContentControl { Style = UiFactory.S("Orbit.WindowFrame"), Content = root };
        PreviewKeyDown += OnKey;
        Deactivated += (_, _) => SafeClose();
        Loaded += (_, _) =>
        {
            var wa = SystemParameters.WorkArea;
            Left = wa.Left + (wa.Width - ActualWidth) / 2;
            Top = wa.Top + wa.Height * 0.18;
            _query.Focus();
            Motion.Settle((FrameworkElement)Content, 0.97, 200);
            _host.Sound.Play(SoundEvents.PanelOpen);
            Refresh();
        };
    }

    private static ControlTemplate PlainTextBoxTemplate()
    {
        var t = new ControlTemplate(typeof(TextBox));
        var sv = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        sv.SetValue(ScrollViewer.FocusableProperty, false);
        sv.SetValue(ScrollViewer.HorizontalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        sv.SetValue(ScrollViewer.VerticalScrollBarVisibilityProperty, ScrollBarVisibility.Hidden);
        t.VisualTree = sv;
        return t;
    }

    private void Refresh()
    {
        _results.Items.Clear();
        var q = _query.Text.Trim();
        IEnumerable<SearchResult> results;
        if (q.Length == 0)
        {
            var favs = _host.Config.Favorites.Take(5).Select(f => new SearchResult(new SearchEntry(Path.GetFileNameWithoutExtension(f) is { Length: > 0 } n ? n : f, Loc.T("command.favorite"), SearchCategory.Shortcut, f, ShellLauncher.ItemFromTarget(f).Kind, ""), 1));
            var recent = _host.Config.Recent.Take(7).Select(r => new SearchResult(new SearchEntry(r.DisplayName, Loc.T("command.recent"), SearchCategory.Recent, r.Target, r.Kind), 1));
            results = favs.Concat(recent);
        }
        else
        {
            var favorites = new HashSet<string>(_host.Config.Favorites, StringComparer.OrdinalIgnoreCase);
            results = _host.Search.Query(q, 12, favorites);
            // A typed absolute path or URL can be opened directly.
            if ((Path.IsPathFullyQualified(q) && (File.Exists(q) || Directory.Exists(q))) || q.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                var item = ShellLauncher.ItemFromTarget(q);
                results = results.Prepend(new SearchResult(new SearchEntry(item.DisplayName, q, SearchCategory.Document, q, item.Kind), 2000));
            }
        }
        foreach (var r in results) _results.Items.Add(Row(r));
        if (_results.Items.Count > 0) _results.SelectedIndex = 0;
        _results.Visibility = _results.Items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _hint.Text = q.Length > 0 && _results.Items.Count == 0 ? Loc.T("command.noResults", q) : Loc.T("command.hint");
    }

    private ListBoxItem Row(SearchResult r)
    {
        var e = r.Entry;
        var grid = new DockPanel();
        FrameworkElement icon;
        var img = e.Kind is ItemKind.Shortcut or ItemKind.Application or ItemKind.File or ItemKind.Folder && e.Category != SearchCategory.Space
            ? IconProvider.Get(e.Target) : null;
        if (img is not null) icon = new Image { Source = img, Width = 24, Height = 24 };
        else icon = UiFactory.Glyph(e.Glyph ?? Glyphs.App, 15, "Orbit.Brush.Accent");
        var iconHost = new Border { Width = 32, Height = 32, Child = icon, Margin = new Thickness(0, 0, 12, 0) };
        DockPanel.SetDock(iconHost, Dock.Left);
        grid.Children.Add(iconHost);
        var chip = new Border { Style = UiFactory.S("Orbit.Chip"), Child = new TextBlock { Text = Loc.T("category." + e.Category), FontSize = 10.5 } };
        chip.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Hover");
        DockPanel.SetDock(chip, Dock.Right);
        grid.Children.Add(chip);
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = e.Title, Style = UiFactory.S("Orbit.Text"), FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis });
        if (!string.IsNullOrEmpty(e.Subtitle))
        {
            text.Children.Add(new TextBlock { Text = e.Subtitle, Style = UiFactory.S("Orbit.Text.Caption"), TextTrimming = TextTrimming.CharacterEllipsis });
        }
        grid.Children.Add(text);
        var item = new ListBoxItem { Content = grid, Tag = e };
        AutomationProperties.SetName(item, e.Title);
        return item;
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        switch (e.Key)
        {
            case Key.Escape:
                SafeClose();
                e.Handled = true;
                break;
            case Key.Down:
                if (_results.Items.Count > 0) _results.SelectedIndex = Math.Min(_results.Items.Count - 1, _results.SelectedIndex + 1);
                _results.ScrollIntoView(_results.SelectedItem);
                e.Handled = true;
                break;
            case Key.Up:
                if (_results.Items.Count > 0) _results.SelectedIndex = Math.Max(0, _results.SelectedIndex - 1);
                _results.ScrollIntoView(_results.SelectedItem);
                e.Handled = true;
                break;
            case Key.Enter:
                Execute(Keyboard.Modifiers.HasFlag(ModifierKeys.Control));
                e.Handled = true;
                break;
        }
    }

    private void Execute(bool reveal)
    {
        if ((_results.SelectedItem as ListBoxItem)?.Tag is not SearchEntry e) return;
        SafeClose();
        if (e.Target.StartsWith("space:", StringComparison.Ordinal))
        {
            var s = _host.Config.Spaces.FirstOrDefault(x => x.Id == e.Target[6..]);
            if (s is not null) { s.Hidden = false; _host.SwitchSpace(s); }
            return;
        }
        if (e.Target.StartsWith("studio:", StringComparison.Ordinal))
        {
            App.Instance.OpenStudio(e.Target[7..]);
            return;
        }
        if (e.Target.StartsWith("action:", StringComparison.Ordinal))
        {
            App.Instance.RunAction(e.Target[7..]);
            return;
        }
        if (reveal && e.Kind != ItemKind.SystemTool)
        {
            ShellLauncher.RevealInExplorer(e.Target);
            return;
        }
        var item = FindExisting(e.Target) ?? new OrbitItem { Kind = e.Kind, Target = e.Target, DisplayName = e.Title };
        _host.Launch(item);
    }

    private OrbitItem? FindExisting(string target) =>
        _host.Config.Spaces.SelectMany(s => s.Panels).SelectMany(p => p.Items).FirstOrDefault(i => string.Equals(i.Target, target, StringComparison.OrdinalIgnoreCase));

    private void SafeClose()
    {
        if (_closing) return;
        _closing = true;
        Close();
    }

    public FrameworkElement DetachRoot(string query)
    {
        _query.Text = query;
        Refresh();
        var c = (FrameworkElement)Content;
        Content = null;
        return c;
    }
}
