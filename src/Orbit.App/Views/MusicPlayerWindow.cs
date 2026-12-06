using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Orbit.App.Services;
using Orbit.Core.Localization;
using Orbit.Core.Music;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

/// <summary>
/// ORBIT Music: a minimalist player with the classic feature set (playlist, shuffle/repeat, seek, volume,
/// balance, 10-band equalizer with presets, spectrum visualizer, M3U, media keys) plus a one-line mini mode.
/// Minimizing hides it to the tray; music keeps playing. Closing stops playback.
/// </summary>
// _keys is released in OnClosed, the WPF lifecycle hook for windows.
#pragma warning disable CA1001
public sealed class MusicPlayerWindow : Window
#pragma warning restore CA1001
{
    private const int BarCount = 28;
    private readonly MusicController _c;
    private readonly OrbitHost _host;
    private readonly DispatcherTimer _timer = new(DispatcherPriority.Render);
    private readonly ContentControl _frame = new();
    private readonly Border _host2 = new();
    private readonly TextBlock _title = new() { FontSize = 15, FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _info = new() { FontSize = 11, Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly TextBlock _time = new() { FontSize = 30, FontFamily = new FontFamily("Cascadia Mono, Consolas"), Cursor = Cursors.Hand };
    private readonly TextBlock _miniTitle = new() { FontSize = 12.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _miniTime = new() { FontSize = 12, FontFamily = new FontFamily("Cascadia Mono, Consolas"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
    private readonly Slider _seek = new() { Minimum = 0, Maximum = 1 };
    private readonly Canvas _vis = new() { Height = 58, ClipToBounds = true };
    private readonly Rectangle[] _bars = new Rectangle[BarCount];
    private readonly Rectangle[] _caps = new Rectangle[BarCount];
    private readonly float[] _levels = new float[BarCount];
    private readonly double[] _capPos = new double[BarCount];
    private readonly ListBox _list = new() { MaxHeight = 230, MinHeight = 120 };
    private readonly TextBox _filter = new() { MinHeight = 28 };
    private readonly List<Button> _playButtons = [];
    private readonly TextBlock _empty = UiFactory.Text(Loc.T("music.empty"), "Orbit.Text.Caption");
    private Button? _shuffleBtn;
    private Button? _repeatBtn;
    private Button? _pinBtn;
    private FrameworkElement? _full;
    private FrameworkElement? _mini;
    private FrameworkElement? _tabBody;
    private RadioButton? _eqTab;
    private bool _seeking;
    private bool _remaining;
    private MediaKeys? _keys;

    private sealed record Row(int Index, string Text)
    {
        public override string ToString() => Text;
    }

    public MusicPlayerWindow(MusicController controller, OrbitHost host)
    {
        _c = controller;
        _host = host;
        Style = UiFactory.S("Orbit.Window");
        ResizeMode = ResizeMode.NoResize;
        SizeToContent = SizeToContent.WidthAndHeight;
        Title = "ORBIT Music";
        Topmost = _c.Settings.AlwaysOnTop;
        ShowInTaskbar = true;
        AllowDrop = true;
        Icon = System.Windows.Media.Imaging.BitmapFrame.Create(new Uri("pack://application:,,,/KB-ORBIT;component/Assets/orbit-isotype-256.png"));

        SetResourceReference(ForegroundProperty, "Orbit.Brush.TextPrimary");
        foreach (var t in new[] { _title, _info, _miniTitle }) t.SetResourceReference(TextBlock.ForegroundProperty, "Orbit.Brush.TextPrimary");
        _frame.SetResourceReference(ForegroundProperty, "Orbit.Brush.TextPrimary");
        _frame.Style = UiFactory.S("Orbit.WindowFrame");
        _frame.Content = _host2;
        Content = _frame;
        _full = BuildFull();
        _mini = BuildMini();
        ApplyMode(animate: false);

        _timer.Interval = TimeSpan.FromMilliseconds(host.Effects.AnimationsEnabled ? 33 : 100);
        _timer.Tick += (_, _) => Tick();
        IsVisibleChanged += (_, _) => { if (IsVisible) _timer.Start(); else _timer.Stop(); };

        _c.StateChanged += OnState;
        _c.PlaylistChanged += RefreshList;
        _host.AppearanceChanged += PaintBars;
        DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None; e.Handled = true; };
        Drop += (_, e) => { if (e.Data.GetData(DataFormats.FileDrop) is string[] files) AddAndMaybePlay(files); };
        PreviewKeyDown += OnKey;
        LocationChanged += (_, _) => { if (IsLoaded) { _c.Settings.WindowLeft = Left; _c.Settings.WindowTop = Top; _host.MarkDirty(); } };
        SourceInitialized += (_, _) =>
        {
            if (_c.Settings.MediaKeys) _keys = new MediaKeys(this, OnMediaKey);
        };
        Loaded += (_, _) => { PlaceWindow(); PaintBars(); };
        RefreshList();
        OnState();
    }

    /// <summary>For snapshots: the window's visual tree without the window chrome.</summary>
    public FrameworkElement DetachRoot(bool equalizer = false)
    {
        if (equalizer && _eqTab is not null) _eqTab.IsChecked = true;
        Content = null;
        return _frame;
    }

    // ================================================================== layout

    private FrameworkElement BuildFull()
    {
        var root = new StackPanel { Width = 430, Margin = new Thickness(18, 14, 18, 16) };
        root.Children.Add(Header());

        // Now playing.
        var np = new Grid { Margin = new Thickness(0, 12, 0, 0) };
        var npBg = new Border { CornerRadius = new CornerRadius(12), Opacity = 0.9 };
        npBg.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.HeroGradient");
        np.Children.Add(npBg);
        var npRim = new Border { CornerRadius = new CornerRadius(12), BorderThickness = new Thickness(1), IsHitTestVisible = false };
        npRim.SetResourceReference(Border.BorderBrushProperty, "Orbit.Brush.NeonRim");
        np.Children.Add(npRim);
        var npc = new StackPanel { Margin = new Thickness(14, 10, 14, 10) };
        npc.Children.Add(_title);
        npc.Children.Add(_info);
        var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        _time.SetResourceReference(TextBlock.ForegroundProperty, "Orbit.Brush.Accent");
        _time.SetResourceReference(EffectProperty, "Orbit.Effect.NeonGlow");
        _time.VerticalAlignment = VerticalAlignment.Bottom;
        _time.Margin = new Thickness(0, 0, 14, 0);
        _time.ToolTip = Loc.T("music.timeToggle");
        _time.MouseLeftButtonUp += (_, _) => { _remaining = !_remaining; Tick(); };
        DockPanel.SetDock(_time, Dock.Left);
        row.Children.Add(_time);
        for (var i = 0; i < BarCount; i++)
        {
            _bars[i] = new Rectangle { Width = 6, RadiusX = 1.5, RadiusY = 1.5, Height = 2 };
            _caps[i] = new Rectangle { Width = 6, Height = 2, Opacity = 0.9 };
            _caps[i].SetResourceReference(Shape.FillProperty, "Orbit.Brush.TextPrimary");
            _vis.Children.Add(_bars[i]);
            _vis.Children.Add(_caps[i]);
        }
        _vis.SizeChanged += (_, _) => LayoutBars();
        row.Children.Add(_vis);
        npc.Children.Add(row);
        np.Children.Add(npc);
        root.Children.Add(np);

        // Seek.
        _seek.Margin = new Thickness(0, 10, 0, 0);
        _seek.PreviewMouseLeftButtonDown += (_, _) => _seeking = true;
        _seek.PreviewMouseLeftButtonUp += (_, _) => { _c.Engine.Position = TimeSpan.FromSeconds(_seek.Value); _seeking = false; };
        _seek.PreviewKeyUp += (_, _) => _c.Engine.Position = TimeSpan.FromSeconds(_seek.Value);
        System.Windows.Automation.AutomationProperties.SetName(_seek, Loc.T("music.seek"));
        root.Children.Add(_seek);

        // Transport.
        var transport = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
        var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        left.Children.Add(UiFactory.IconButton(Glyphs.Previous, Loc.T("music.prev"), _c.Previous, 34));
        var play = PlayButton(46);
        play.Margin = new Thickness(4, 0, 4, 0);
        left.Children.Add(play);
        left.Children.Add(UiFactory.IconButton(Glyphs.Next, Loc.T("music.next"), _c.Next, 34));
        left.Children.Add(UiFactory.IconButton(Glyphs.Stop, Loc.T("music.stop"), _c.Stop, 34));
        _shuffleBtn = UiFactory.IconButton(Glyphs.Shuffle, Loc.T("music.shuffle"), () => _c.SetShuffle(!_c.Settings.Shuffle), 32);
        _shuffleBtn.Margin = new Thickness(10, 0, 0, 0);
        left.Children.Add(_shuffleBtn);
        _repeatBtn = UiFactory.IconButton(Glyphs.RepeatAll, Loc.T("music.repeat"), _c.CycleRepeat, 32);
        left.Children.Add(_repeatBtn);
        transport.Children.Add(left);

        var vol = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
        vol.Children.Add(UiFactory.Glyph(Glyphs.Volume, 13, "Orbit.Brush.TextSecondary"));
        var volume = new Slider { Width = 96, Minimum = 0, Maximum = 1, Value = _c.Settings.Volume, Margin = new Thickness(6, 0, 0, 0), ToolTip = Loc.T("music.volume") };
        System.Windows.Automation.AutomationProperties.SetName(volume, Loc.T("music.volume"));
        volume.ValueChanged += (_, e) => _c.SetVolume(e.NewValue);
        vol.Children.Add(volume);
        transport.Children.Add(vol);
        root.Children.Add(transport);

        var balRow = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
        var balLabel = UiFactory.Text(Loc.T("music.balance"), "Orbit.Text.Caption");
        balLabel.VerticalAlignment = VerticalAlignment.Center;
        balLabel.Width = 70;
        DockPanel.SetDock(balLabel, Dock.Left);
        balRow.Children.Add(balLabel);
        var balance = new Slider { Minimum = -1, Maximum = 1, Value = _c.Settings.Balance, ToolTip = Loc.T("music.balanceTip") };
        balance.MouseDoubleClick += (_, _) => balance.Value = 0;
        balance.ValueChanged += (_, e) => _c.SetBalance(Math.Abs(e.NewValue) < 0.05 ? 0 : e.NewValue);
        balRow.Children.Add(balance);
        root.Children.Add(balRow);

        // Drop-down sections: playlist / equalizer.
        var tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 6) };
        var tList = Tab(Glyphs.List, Loc.T("music.playlist"));
        var tEq = Tab(Glyphs.Equalizer, Loc.T("music.equalizer"));
        tabs.Children.Add(tList);
        tabs.Children.Add(tEq);
        root.Children.Add(tabs);
        var body = new ContentControl { Focusable = false };
        root.Children.Add(body);
        var playlist = BuildPlaylist();
        var eq = BuildEqualizer();
        tList.Checked += (_, _) => Swap(body, playlist);
        tEq.Checked += (_, _) => Swap(body, eq);
        tList.IsChecked = true;
        _eqTab = tEq;
        return root;
    }

    private static RadioButton Tab(string glyph, string text)
    {
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(UiFactory.Glyph(glyph, 12));
        sp.Children.Add(new TextBlock { Text = text, Margin = new Thickness(7, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
        return new RadioButton { Content = sp, GroupName = "musicTabs", Style = UiFactory.S("Orbit.Tab"), Margin = new Thickness(0, 0, 4, 0) };
    }

    private void Swap(ContentControl host, FrameworkElement content)
    {
        host.Content = content;
        _tabBody = content;
        WallpaperFlyout.DropIn(content);
    }

    private FrameworkElement BuildMini()
    {
        var root = new DockPanel { Width = 430, Margin = new Thickness(12, 8, 10, 8) };
        var badge = MusicBadge(28);
        badge.Margin = new Thickness(0, 0, 10, 0);
        badge.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        DockPanel.SetDock(badge, Dock.Left);
        root.Children.Add(badge);
        var right = new StackPanel { Orientation = Orientation.Horizontal };
        right.Children.Add(UiFactory.IconButton(Glyphs.Previous, Loc.T("music.prev"), _c.Previous, 28));
        right.Children.Add(PlayButton(32));
        right.Children.Add(UiFactory.IconButton(Glyphs.Next, Loc.T("music.next"), _c.Next, 28));
        right.Children.Add(UiFactory.IconButton(Glyphs.FullMode, Loc.T("music.fullMode"), ToggleMode, 28));
        right.Children.Add(UiFactory.IconButton(Glyphs.Minimize, Loc.T("music.hide"), HideToTray, 28));
        right.Children.Add(UiFactory.IconButton(Glyphs.Close, Loc.T("music.close"), Close, 28));
        DockPanel.SetDock(right, Dock.Right);
        root.Children.Add(right);
        _miniTime.SetResourceReference(TextBlock.ForegroundProperty, "Orbit.Brush.Accent");
        DockPanel.SetDock(_miniTime, Dock.Right);
        root.Children.Add(_miniTime);
        _miniTitle.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        root.Children.Add(_miniTitle);
        return root;
    }

    private FrameworkElement Header()
    {
        var h = new DockPanel { Background = Brushes.Transparent };
        h.MouseLeftButtonDown += (_, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };
        var badge = MusicBadge(30);
        DockPanel.SetDock(badge, Dock.Left);
        h.Children.Add(badge);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal };
        _pinBtn = UiFactory.IconButton(Glyphs.Pin, Loc.T("music.pin"), () => { Topmost = !Topmost; _c.Settings.AlwaysOnTop = Topmost; _host.MarkDirty(); MarkToggle(_pinBtn, Topmost); }, 28);
        buttons.Children.Add(_pinBtn);
        buttons.Children.Add(UiFactory.IconButton(Glyphs.MiniMode, Loc.T("music.miniMode"), ToggleMode, 28));
        buttons.Children.Add(UiFactory.IconButton(Glyphs.Minimize, Loc.T("music.hide"), HideToTray, 28));
        buttons.Children.Add(UiFactory.IconButton(Glyphs.Close, Loc.T("music.close"), Close, 28));
        DockPanel.SetDock(buttons, Dock.Right);
        h.Children.Add(buttons);
        var t = UiFactory.Text("ORBIT Music", "Orbit.Text.Subtitle");
        t.SetResourceReference(TextBlock.ForegroundProperty, "Orbit.Brush.NeonGradient");
        t.FontWeight = FontWeights.SemiBold;
        t.Margin = new Thickness(10, 0, 0, 0);
        t.VerticalAlignment = VerticalAlignment.Center;
        h.Children.Add(t);
        MarkToggle(_pinBtn, Topmost);
        return h;
    }

    private static Border MusicBadge(double size)
    {
        var b = new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.3) };
        b.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.NeonGradient");
        b.SetResourceReference(EffectProperty, "Orbit.Effect.NeonGlow");
        b.Child = UiFactory.Glyph(Glyphs.Music, size * 0.48, "Orbit.Brush.AccentText");
        return b;
    }

    private Button PlayButton(double size)
    {
        var b = new Button { Style = UiFactory.S("Orbit.Button.Accent"), Width = size, Height = size, Padding = new Thickness(0), ToolTip = Loc.T("music.play") };
        b.SetResourceReference(EffectProperty, "Orbit.Effect.NeonGlow");
        b.Content = UiFactory.Glyph(Glyphs.Play, size * 0.4, "Orbit.Brush.AccentText");
        b.Click += (_, _) => _c.TogglePlay();
        System.Windows.Automation.AutomationProperties.SetName(b, Loc.T("music.play"));
        _playButtons.Add(b);
        return b;
    }

    private FrameworkElement BuildPlaylist()
    {
        var root = new StackPanel();
        var hint = UiFactory.Text(Loc.T("music.filter"), "Orbit.Text.Caption");
        hint.IsHitTestVisible = false;
        hint.Margin = new Thickness(10, 0, 0, 0);
        hint.VerticalAlignment = VerticalAlignment.Center;
        var field = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        field.Children.Add(_filter);
        field.Children.Add(hint);
        _filter.TextChanged += (_, _) => { hint.Visibility = _filter.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed; RefreshList(); };
        System.Windows.Automation.AutomationProperties.SetName(_filter, Loc.T("music.filter"));
        root.Children.Add(field);

        _list.SelectionMode = SelectionMode.Single;
        VirtualizingPanel.SetIsVirtualizing(_list, true);
        _list.MouseDoubleClick += (_, _) => { if (_list.SelectedItem is Row r) _c.PlayIndex(r.Index); };
        _list.KeyDown += (_, e) =>
        {
            if (_list.SelectedItem is not Row r) return;
            if (e.Key == Key.Enter) { _c.PlayIndex(r.Index); e.Handled = true; }
            else if (e.Key == Key.Delete) { _c.Remove(r.Index); e.Handled = true; }
        };
        System.Windows.Automation.AutomationProperties.SetName(_list, Loc.T("music.playlist"));
        root.Children.Add(_list);

        _empty.TextWrapping = TextWrapping.Wrap;
        _empty.Margin = new Thickness(4, 6, 4, 0);
        root.Children.Add(_empty);

        var bar = new WrapPanel { Margin = new Thickness(0, 8, 0, 0) };
        bar.Children.Add(Small(Loc.T("music.addFiles"), Glyphs.Add, AddFiles, accent: true));
        bar.Children.Add(Small(Loc.T("music.addFolder"), Glyphs.Folder, AddFolder));
        bar.Children.Add(Small(Loc.T("music.openList"), Glyphs.List, OpenPlaylist));
        bar.Children.Add(Small(Loc.T("music.saveList"), Glyphs.Save, SavePlaylist));
        var tools = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
        tools.Children.Add(UiFactory.IconButton(Glyphs.Up, Loc.T("music.moveUp"), () => MoveSelected(-1), 30));
        tools.Children.Add(UiFactory.IconButton(Glyphs.Down, Loc.T("music.moveDown"), () => MoveSelected(1), 30));
        tools.Children.Add(UiFactory.IconButton(Glyphs.Delete, Loc.T("music.remove"), () => { if (_list.SelectedItem is Row r) _c.Remove(r.Index); }, 30));
        tools.Children.Add(UiFactory.IconButton(Glyphs.Close, Loc.T("music.clear"), () =>
        {
            if (_c.Nav.Tracks.Count > 0 && OrbitDialog.Confirm(Loc.T("music.clear"), Loc.T("music.clearBody"), Loc.T("music.clear"), danger: true)) _c.Clear();
        }, 30));
        bar.Children.Add(tools);
        root.Children.Add(bar);
        return root;
    }

    private static Button Small(string text, string glyph, Action click, bool accent = false)
    {
        var b = UiFactory.Button(text, click, accent ? "Orbit.Button.Accent" : "Orbit.Button.Ghost", glyph);
        b.Margin = new Thickness(0, 0, 6, 4);
        b.Padding = new Thickness(10, 4, 10, 4);
        return b;
    }

    private FrameworkElement BuildEqualizer()
    {
        var s = _c.Settings;
        var root = new StackPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var enabled = new CheckBox { Content = Loc.T("music.eqOn"), IsChecked = s.EqualizerEnabled, VerticalAlignment = VerticalAlignment.Center };
        DockPanel.SetDock(enabled, Dock.Left);
        top.Children.Add(enabled);
        var presets = new ComboBox { Width = 150, HorizontalAlignment = HorizontalAlignment.Right };
        presets.Items.Add(new ComboBoxItem { Content = Loc.T("music.preset"), IsEnabled = false });
        foreach (var key in Equalizer.Presets.Keys) presets.Items.Add(new ComboBoxItem { Content = Loc.T("music.preset." + key), Tag = key });
        presets.SelectedIndex = 0;
        top.Children.Add(presets);
        root.Children.Add(top);

        var grid = new Grid();
        var sliders = new List<Slider>();
        var labels = new List<TextBlock>();
        for (var i = 0; i <= Equalizer.Bands.Length; i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i <= Equalizer.Bands.Length; i++)
        {
            var band = i - 1; // column 0 is the preamp
            var col = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var value = new TextBlock { FontSize = 10, HorizontalAlignment = HorizontalAlignment.Center, Opacity = 0.75 };
            var sl = new Slider { Minimum = -Equalizer.MaxGain, Maximum = Equalizer.MaxGain, Width = 120, Value = band < 0 ? s.Preamp : s.EqualizerGains[band], SmallChange = 1, LargeChange = 3 };
            sl.LayoutTransform = new RotateTransform(-90);
            sl.MouseDoubleClick += (_, _) => sl.Value = 0;
            var name = band < 0 ? Loc.T("music.preamp") : Equalizer.Bands[band] >= 1000 ? (Equalizer.Bands[band] / 1000).ToString("0.#", CultureInfo.CurrentCulture) + "k" : Equalizer.Bands[band].ToString(CultureInfo.CurrentCulture);
            System.Windows.Automation.AutomationProperties.SetName(sl, (band < 0 ? Loc.T("music.preamp") : name + " Hz"));
            void Show() => value.Text = (sl.Value > 0 ? "+" : string.Empty) + sl.Value.ToString("0", CultureInfo.CurrentCulture);
            Show();
            sl.ValueChanged += (_, _) =>
            {
                Show();
                if (band < 0) s.Preamp = Math.Round(sl.Value);
                else s.EqualizerGains[band] = Math.Round(sl.Value);
                _c.ApplyEqualizer();
            };
            col.Children.Add(value);
            col.Children.Add(sl);
            var label = UiFactory.Text(name, "Orbit.Text.Caption");
            label.HorizontalAlignment = HorizontalAlignment.Center;
            label.FontSize = 10;
            col.Children.Add(label);
            if (band < 0)
            {
                var sep = new Border { Width = 1, Margin = new Thickness(0, 8, 0, 8), HorizontalAlignment = HorizontalAlignment.Right };
                sep.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Border");
                var g = new Grid();
                g.Children.Add(col);
                g.Children.Add(sep);
                Grid.SetColumn(g, i);
                grid.Children.Add(g);
            }
            else
            {
                Grid.SetColumn(col, i);
                grid.Children.Add(col);
                sliders.Add(sl);
            }
        }
        root.Children.Add(grid);

        enabled.Checked += (_, _) => { s.EqualizerEnabled = true; _c.ApplyEqualizer(); };
        enabled.Unchecked += (_, _) => { s.EqualizerEnabled = false; _c.ApplyEqualizer(); };
        presets.SelectionChanged += (_, _) =>
        {
            if (presets.SelectedItem is not ComboBoxItem { Tag: string key } || !Equalizer.Presets.TryGetValue(key, out var gains)) return;
            for (var b = 0; b < sliders.Count; b++) sliders[b].Value = gains[b];
            if (!s.EqualizerEnabled) enabled.IsChecked = true;
        };
        return root;
    }

    // ================================================================== behaviour

    private void ToggleMode()
    {
        _c.Settings.MiniMode = !_c.Settings.MiniMode;
        _host.MarkDirty();
        ApplyMode(animate: true);
    }

    private void ApplyMode(bool animate)
    {
        var content = _c.Settings.MiniMode ? _mini : _full;
        _host2.Child = content;
        if (animate && content is not null) WallpaperFlyout.DropIn(content);
    }

    private void HideToTray()
    {
        Hide();
        _host.ShowToast(Loc.T("music.hidden"));
    }

    private void PlaceWindow()
    {
        var wa = SystemParameters.WorkArea;
        var l = _c.Settings.WindowLeft;
        var t = _c.Settings.WindowTop;
        if (l is null || t is null || l < wa.Left - 100 || l > wa.Right - 100 || t < wa.Top - 20 || t > wa.Bottom - 60)
        {
            l = wa.Right - ActualWidth - 16;
            t = wa.Bottom - ActualHeight - 16;
        }
        Left = l.Value;
        Top = t.Value;
    }

    private void AddAndMaybePlay(IEnumerable<string> paths)
    {
        var wasEmpty = _c.Nav.Tracks.Count == 0;
        var before = _c.Nav.Tracks.Count;
        var n = _c.Add(paths);
        _host.ShowToast(Loc.T("music.added", n));
        if (n > 0 && (wasEmpty || !_c.IsPlaying)) _c.PlayIndex(before);
    }

    private void AddFiles()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog
        {
            Multiselect = true,
            Filter = Loc.T("music.fileFilter") + "|" + string.Join(";", AudioFormats.Extensions.Concat(AudioFormats.PlaylistExtensions).Select(e => "*" + e)),
        };
        if (dlg.ShowDialog(this) == true) AddAndMaybePlay(dlg.FileNames);
    }

    private void AddFolder()
    {
        var dlg = new Microsoft.Win32.OpenFolderDialog { Multiselect = true };
        if (dlg.ShowDialog(this) == true) AddAndMaybePlay(dlg.FolderNames);
    }

    private void OpenPlaylist()
    {
        var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "M3U|*.m3u;*.m3u8" };
        if (dlg.ShowDialog(this) == true) AddAndMaybePlay([dlg.FileName]);
    }

    private void SavePlaylist()
    {
        if (_c.Nav.Tracks.Count == 0) return;
        var dlg = new Microsoft.Win32.SaveFileDialog { Filter = "M3U8|*.m3u8", FileName = "ORBIT Music.m3u8" };
        if (dlg.ShowDialog(this) != true) return;
        try
        {
            _c.SavePlaylist(dlg.FileName);
            _host.ShowToast(Loc.T("music.saved"));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _host.ShowToast(Loc.T("music.saveFailed"));
        }
    }

    private void MoveSelected(int delta)
    {
        if (_list.SelectedItem is not Row r || _filter.Text.Length > 0) return;
        var to = r.Index + delta;
        if (to < 0 || to >= _c.Nav.Tracks.Count) return;
        _c.Move(r.Index, to);
        _list.SelectedIndex = to;
        _list.ScrollIntoView(_list.SelectedItem);
    }

    private void RefreshList()
    {
        var q = _filter.Text.Trim();
        var rows = new List<Row>();
        for (var i = 0; i < _c.Nav.Tracks.Count; i++)
        {
            var name = PlaylistNavigator.DisplayName(_c.Nav.Tracks[i]);
            if (q.Length > 0 && !name.Contains(q, StringComparison.CurrentCultureIgnoreCase)) continue;
            rows.Add(new Row(i, (i == _c.Nav.Current ? "▶  " : "     ") + (i + 1).ToString(CultureInfo.CurrentCulture) + ".  " + name));
        }
        _list.ItemsSource = rows;
        _empty.Visibility = _c.Nav.Tracks.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void OnState()
    {
        var playing = _c.IsPlaying;
        foreach (var b in _playButtons)
        {
            if (b.Content is TextBlock g) g.Text = playing ? Glyphs.Pause : Glyphs.Play;
            b.ToolTip = Loc.T(playing ? "music.pause" : "music.play");
        }
        var title = _c.CurrentTitle ?? Loc.T("music.nothing");
        _title.Text = title;
        _miniTitle.Text = title;
        var e = _c.Engine;
        _info.Text = e.CurrentPath is null
            ? Loc.T("music.formats")
            : string.Join("  ·  ", new[]
            {
                e.Bitrate > 0 ? e.Bitrate.ToString(CultureInfo.CurrentCulture) + " kbps" : null,
                e.SampleRate > 0 ? (e.SampleRate / 1000.0).ToString("0.#", CultureInfo.CurrentCulture) + " kHz" : null,
                e.Channels == 1 ? Loc.T("music.mono") : e.Channels >= 2 ? Loc.T("music.stereo") : null,
                Path.GetExtension(e.CurrentPath).TrimStart('.').ToUpperInvariant(),
            }.Where(x => x is not null));
        _seek.Maximum = Math.Max(1, e.Duration.TotalSeconds);
        MarkToggle(_shuffleBtn, _c.Settings.Shuffle);
        if (_repeatBtn is not null)
        {
            _repeatBtn.Content = _c.Settings.Repeat == RepeatMode.One ? Glyphs.RepeatOne : Glyphs.RepeatAll;
            _repeatBtn.ToolTip = Loc.T("music.repeat." + _c.Settings.Repeat.ToString().ToLowerInvariant());
            MarkToggle(_repeatBtn, _c.Settings.Repeat != RepeatMode.Off);
        }
        RefreshList();
        Tick();
    }

    private static void MarkToggle(Button? b, bool on)
    {
        if (b is null) return;
        if (on) b.SetResourceReference(ForegroundProperty, "Orbit.Brush.Accent");
        else b.ClearValue(ForegroundProperty);
        b.Opacity = on ? 1 : 0.7;
    }

    private void Tick()
    {
        var e = _c.Engine;
        var pos = e.Position;
        var dur = e.Duration;
        var shown = _remaining && dur > TimeSpan.Zero ? "-" + Fmt(dur - pos) : Fmt(pos);
        _time.Text = shown;
        _miniTime.Text = Fmt(pos) + (dur > TimeSpan.Zero ? " / " + Fmt(dur) : string.Empty);
        if (!_seeking) _seek.Value = Math.Min(_seek.Maximum, pos.TotalSeconds);
        if (_c.Settings.MiniMode) return;
        e.GetSpectrum(_levels);
        var h = _vis.ActualHeight;
        for (var i = 0; i < BarCount; i++)
        {
            var bh = Math.Max(2, _levels[i] * h);
            _bars[i].Height = bh;
            Canvas.SetTop(_bars[i], h - bh);
            _capPos[i] = Math.Max(_capPos[i] - 0.9, bh + 2);
            Canvas.SetTop(_caps[i], h - _capPos[i]);
        }
    }

    private void LayoutBars()
    {
        var w = _vis.ActualWidth;
        var step = w / BarCount;
        for (var i = 0; i < BarCount; i++)
        {
            _bars[i].Width = Math.Max(2, step - 2.5);
            _caps[i].Width = _bars[i].Width;
            Canvas.SetLeft(_bars[i], i * step);
            Canvas.SetLeft(_caps[i], i * step);
        }
        Tick();
    }

    /// <summary>Vertical neon gradient for the spectrum bars, rebuilt when the theme changes.</summary>
    private void PaintBars()
    {
        var a = (Color)Application.Current.FindResource("Orbit.Color.Accent");
        var a2 = Application.Current.TryFindResource("Orbit.Color.Accent2") is Color c2 ? c2 : a;
        var brush = new LinearGradientBrush(a2, a, new Point(0, 0), new Point(0, 1)) { MappingMode = BrushMappingMode.Absolute, EndPoint = new Point(0, 58) };
        brush.Freeze();
        foreach (var b in _bars) b.Fill = brush;
    }

    private static string Fmt(TimeSpan t) =>
        t.TotalHours >= 1 ? t.ToString(@"h\:mm\:ss", CultureInfo.InvariantCulture) : t.ToString(@"m\:ss", CultureInfo.InvariantCulture);

    private void OnMediaKey(MediaKey k)
    {
        switch (k)
        {
            case MediaKey.PlayPause: _c.TogglePlay(); break;
            case MediaKey.Next: _c.Next(); break;
            case MediaKey.Previous: _c.Previous(); break;
            case MediaKey.Stop: _c.Stop(); break;
        }
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.OriginalSource is TextBox) return;
        switch (e.Key)
        {
            case Key.Space: _c.TogglePlay(); e.Handled = true; break;
            case Key.Right when Keyboard.Modifiers == ModifierKeys.Control: _c.Next(); e.Handled = true; break;
            case Key.Left when Keyboard.Modifiers == ModifierKeys.Control: _c.Previous(); e.Handled = true; break;
            case Key.Escape: HideToTray(); e.Handled = true; break;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _timer.Stop();
        _keys?.Dispose();
        _c.StateChanged -= OnState;
        _c.PlaylistChanged -= RefreshList;
        _host.AppearanceChanged -= PaintBars;
        _c.Stop();
        base.OnClosed(e);
    }
}
