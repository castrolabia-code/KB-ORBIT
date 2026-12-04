using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Orbit.App.Services;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

/// <summary>
/// ORBIT Widgets: a retractable side panel. Widgets are built when opened and every timer stops
/// when it closes, so hidden widgets cost nothing.
/// </summary>
public sealed class WidgetSidebar : Grid, IDisposable
{
    private readonly OrbitHost _host;
    private readonly Border _handle;
    private readonly ScrollViewer _panel;
    private readonly StackPanel _stack = new();
    private readonly DispatcherTimer _clockTimer = new(DispatcherPriority.Background);
    private readonly DispatcherTimer _metricsTimer = new(DispatcherPriority.Background);
    private readonly SystemMetrics _metrics = new();
    private TextBlock? _time, _date;
    private Canvas? _analog;
    private StackPanel? _metricsHost;
    private DateTime _calendarMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private StackPanel? _calendarHost;

    public bool IsOpen { get; private set; }

    public WidgetSidebar(OrbitHost host)
    {
        _host = host;
        HorizontalAlignment = HorizontalAlignment.Right;
        VerticalAlignment = VerticalAlignment.Stretch;
        Margin = new Thickness(0, 76, 0, 96);

        _handle = new Border { Width = 6, Height = 96, CornerRadius = new CornerRadius(3, 0, 0, 3), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Cursor = Cursors.Hand, Opacity = 0.45, ToolTip = Loc.T("widgets.open") };
        _handle.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Accent");
        _handle.MouseEnter += (_, _) => _handle.Opacity = 1;
        _handle.MouseLeave += (_, _) => _handle.Opacity = 0.45;
        _handle.MouseLeftButtonUp += (_, _) => Toggle(true);
        Children.Add(_handle);

        _stack.Margin = new Thickness(0, 0, 4, 0);
        _panel = new ScrollViewer { Content = _stack, Width = 328, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 14, 0), Visibility = Visibility.Collapsed, Focusable = false };
        Children.Add(_panel);

        _clockTimer.Tick += (_, _) => UpdateClock();
        _metricsTimer.Tick += (_, _) => UpdateMetrics();
        host.StudioSilenceChanged += _ => { if (IsOpen) Restart(); };
    }

    public void Toggle(bool? open = null)
    {
        var target = open ?? !IsOpen;
        if (target == IsOpen) return;
        IsOpen = target;
        _host.Sound.Play(target ? SoundEvents.WidgetExpand : SoundEvents.WidgetCollapse);
        if (target)
        {
            Build();
            _handle.Visibility = Visibility.Collapsed;
            Motion.SlideIn(_panel, 40, 0, 260);
            Restart();
        }
        else
        {
            _clockTimer.Stop();
            _metricsTimer.Stop();
            Motion.SlideOut(_panel, 40, 0, 180, () => { _stack.Children.Clear(); _handle.Visibility = Visibility.Visible; });
        }
    }

    private void Restart()
    {
        _clockTimer.Interval = TimeSpan.FromSeconds(_host.StudioSilenceActive ? 30 : 1);
        _metricsTimer.Interval = _host.Effects.WidgetRefresh;
        _clockTimer.Start();
        if (_metricsHost is not null) _metricsTimer.Start();
        UpdateClock();
        UpdateMetrics();
    }

    private void Build()
    {
        _stack.Children.Clear();
        var w = _host.Config.Widgets;
        var header = new DockPanel { Margin = new Thickness(4, 0, 0, 10) };
        var close = UiFactory.IconButton(Glyphs.Close, Loc.T("widgets.close"), () => Toggle(false), 28);
        DockPanel.SetDock(close, Dock.Right);
        header.Children.Add(close);
        header.Children.Add(new TextBlock { Text = "ORBIT Widgets", Style = UiFactory.S("Orbit.Text.Overline"), VerticalAlignment = VerticalAlignment.Center });
        _stack.Children.Add(header);

        _stack.Children.Add(Widget(BuildClock()));
        if (w.ShowCalendar) _stack.Children.Add(Widget(BuildCalendar(), Loc.T("widgets.calendar"), Glyphs.Calendar));
        if (w.ShowSystemMonitor) _stack.Children.Add(Widget(BuildMetrics(), Loc.T("widgets.system"), Glyphs.Monitor));
        if (w.ShowNotes) _stack.Children.Add(Widget(BuildNotes(), Loc.T("widgets.notes"), Glyphs.Note));
        if (w.ShowRecent && _host.Config.Privacy.RecentHistoryEnabled) _stack.Children.Add(Widget(BuildRecent(), Loc.T("widgets.recent"), Glyphs.Recent));
    }

    private static ContentControl Widget(UIElement body, string? title = null, string? glyph = null)
    {
        var sp = new StackPanel();
        if (title is not null)
        {
            var h = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            h.Children.Add(UiFactory.Glyph(glyph ?? Glyphs.Widgets, 12, "Orbit.Brush.Accent"));
            h.Children.Add(new TextBlock { Text = title, Style = UiFactory.S("Orbit.Text.Overline"), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(h);
        }
        sp.Children.Add(body);
        var card = UiFactory.Card(sp, new Thickness(18, 16, 18, 16));
        card.Margin = new Thickness(0, 0, 0, 12);
        return card;
    }

    // ------------------------------------------------------------------ clock

    private UIElement BuildClock()
    {
        var sp = new StackPanel();
        if (_host.Config.Widgets.ClockAnalog)
        {
            _analog = new Canvas { Width = 120, Height = 120, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 8) };
            sp.Children.Add(_analog);
        }
        else
        {
            _analog = null;
        }
        _time = new TextBlock { Style = UiFactory.S("Orbit.Text.Display"), FontSize = 44, HorizontalAlignment = HorizontalAlignment.Left };
        _date = new TextBlock { Style = UiFactory.S("Orbit.Text.Secondary") };
        sp.Children.Add(_time);
        sp.Children.Add(_date);
        sp.MouseLeftButtonUp += (_, _) => { _host.Config.Widgets.Clock24h = !_host.Config.Widgets.Clock24h; _host.MarkDirty(); UpdateClock(); };
        sp.ToolTip = Loc.T("widgets.clockTip");
        return sp;
    }

    private void UpdateClock()
    {
        if (_time is null || _date is null) return;
        var now = DateTime.Now;
        _time.Text = now.ToString(_host.Config.Widgets.Clock24h ? "HH:mm" : "h:mm tt", CultureInfo.CurrentCulture);
        var date = now.ToString("dddd, d MMMM yyyy", CultureInfo.CurrentCulture);
        _date.Text = char.ToUpper(date[0], CultureInfo.CurrentCulture) + date[1..];
        if (_analog is not null) DrawAnalog(now);
    }

    private void DrawAnalog(DateTime now)
    {
        _analog!.Children.Clear();
        var face = new Ellipse { Width = 120, Height = 120, StrokeThickness = 1.5 };
        face.SetResourceReference(Shape.StrokeProperty, "Orbit.Brush.BorderStrong");
        _analog.Children.Add(face);
        for (var i = 0; i < 12; i++)
        {
            var a = i * Math.PI / 6;
            var tick = new Line { X1 = 60 + Math.Sin(a) * 52, Y1 = 60 - Math.Cos(a) * 52, X2 = 60 + Math.Sin(a) * 57, Y2 = 60 - Math.Cos(a) * 57, StrokeThickness = i % 3 == 0 ? 2 : 1 };
            tick.SetResourceReference(Shape.StrokeProperty, "Orbit.Brush.TextSecondary");
            _analog.Children.Add(tick);
        }
        void Hand(double angle, double len, double thick, string brush)
        {
            var l = new Line { X1 = 60, Y1 = 60, X2 = 60 + Math.Sin(angle) * len, Y2 = 60 - Math.Cos(angle) * len, StrokeThickness = thick, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            l.SetResourceReference(Shape.StrokeProperty, brush);
            _analog!.Children.Add(l);
        }
        Hand((now.Hour % 12 + now.Minute / 60.0) * Math.PI / 6, 30, 3.5, "Orbit.Brush.TextPrimary");
        Hand((now.Minute + now.Second / 60.0) * Math.PI / 30, 44, 2.5, "Orbit.Brush.TextPrimary");
        if (!_host.StudioSilenceActive) Hand(now.Second * Math.PI / 30, 48, 1, "Orbit.Brush.Accent");
        var core = new Ellipse { Width = 7, Height = 7 };
        core.SetResourceReference(Shape.FillProperty, "Orbit.Brush.Accent");
        Canvas.SetLeft(core, 56.5);
        Canvas.SetTop(core, 56.5);
        _analog.Children.Add(core);
    }

    // ------------------------------------------------------------------ calendar

    private UIElement BuildCalendar()
    {
        _calendarHost = new StackPanel();
        RenderCalendar();
        return _calendarHost;
    }

    private void RenderCalendar()
    {
        if (_calendarHost is null) return;
        _calendarHost.Children.Clear();
        var culture = CultureInfo.CurrentUICulture;
        var nav = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
        var next = UiFactory.IconButton(Glyphs.Forward, Loc.T("widgets.nextMonth"), () => { _calendarMonth = _calendarMonth.AddMonths(1); RenderCalendar(); }, 26);
        var prev = UiFactory.IconButton(Glyphs.Back, Loc.T("widgets.prevMonth"), () => { _calendarMonth = _calendarMonth.AddMonths(-1); RenderCalendar(); }, 26);
        DockPanel.SetDock(next, Dock.Right);
        DockPanel.SetDock(prev, Dock.Right);
        nav.Children.Add(next);
        nav.Children.Add(prev);
        var month = _calendarMonth.ToString("MMMM yyyy", culture);
        nav.Children.Add(new TextBlock { Text = char.ToUpper(month[0], culture) + month[1..], Style = UiFactory.S("Orbit.Text.Subtitle"), FontSize = 13.5, VerticalAlignment = VerticalAlignment.Center });
        _calendarHost.Children.Add(nav);

        var grid = new UniformGrid7();
        var first = (int)culture.DateTimeFormat.FirstDayOfWeek;
        for (var i = 0; i < 7; i++)
        {
            var name = culture.DateTimeFormat.AbbreviatedDayNames[(first + i) % 7];
            grid.Add(new TextBlock { Text = name[..Math.Min(2, name.Length)], Style = UiFactory.S("Orbit.Text.Caption"), HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 4) });
        }
        var offset = ((int)_calendarMonth.DayOfWeek - first + 7) % 7;
        for (var i = 0; i < offset; i++) grid.Add(new Border());
        var days = DateTime.DaysInMonth(_calendarMonth.Year, _calendarMonth.Month);
        var events = _host.Config.Widgets.Events;
        for (var d = 1; d <= days; d++)
        {
            var date = new DateOnly(_calendarMonth.Year, _calendarMonth.Month, d);
            var isToday = date == DateOnly.FromDateTime(DateTime.Today);
            var has = events.Any(e => e.Date == date);
            var cell = new Border { Height = 30, Margin = new Thickness(1), CornerRadius = new CornerRadius(8), Cursor = Cursors.Hand, Background = Brushes.Transparent };
            if (isToday) cell.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Accent");
            var sp = new Grid();
            var t = new TextBlock { Text = d.ToString(culture), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            t.SetResourceReference(TextBlock.ForegroundProperty, isToday ? "Orbit.Brush.AccentText" : "Orbit.Brush.TextPrimary");
            if (isToday) t.FontWeight = FontWeights.SemiBold;
            sp.Children.Add(t);
            if (has)
            {
                var dot = new Ellipse { Width = 4, Height = 4, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 3) };
                dot.SetResourceReference(Shape.FillProperty, isToday ? "Orbit.Brush.AccentText" : "Orbit.Brush.Accent");
                sp.Children.Add(dot);
                cell.ToolTip = string.Join("\n", events.Where(e => e.Date == date).Select(e => e.Title));
            }
            cell.Child = sp;
            cell.MouseEnter += (_, _) => { if (!isToday) cell.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Hover"); };
            cell.MouseLeave += (_, _) => { if (!isToday) cell.Background = Brushes.Transparent; };
            cell.MouseLeftButtonUp += (_, _) => DayClicked(date);
            grid.Add(cell);
        }
        _calendarHost.Children.Add(grid.Panel);

        var upcoming = events.Where(e => e.Date >= DateOnly.FromDateTime(DateTime.Today)).OrderBy(e => e.Date).Take(3).ToList();
        foreach (var e in upcoming)
        {
            var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            var del = UiFactory.IconButton(Glyphs.Delete, Loc.T("common.delete"), () => { events.Remove(e); _host.MarkDirty(); RenderCalendar(); }, 24);
            del.FontSize = 11;
            DockPanel.SetDock(del, Dock.Right);
            row.Children.Add(del);
            var when = new TextBlock { Text = e.Date.ToString("d MMM", culture), Style = UiFactory.S("Orbit.Text.Caption"), Width = 52, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(when, Dock.Left);
            row.Children.Add(when);
            row.Children.Add(new TextBlock { Text = e.Title, Style = UiFactory.S("Orbit.Text"), TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            _calendarHost.Children.Add(row);
        }
    }

    private void DayClicked(DateOnly date)
    {
        var title = OrbitDialog.Prompt(Loc.T("widgets.newEvent"), date.ToString("D", CultureInfo.CurrentCulture), string.Empty);
        if (string.IsNullOrWhiteSpace(title)) return;
        _host.Config.Widgets.Events.Add(new CalendarEvent { Date = date, Title = title });
        _host.Sound.Play(SoundEvents.Save);
        _host.MarkDirty();
        RenderCalendar();
    }

    // ------------------------------------------------------------------ system monitor

    private UIElement BuildMetrics()
    {
        _metricsHost = new StackPanel();
        return _metricsHost;
    }

    private void UpdateMetrics()
    {
        if (_metricsHost is null) return;
        var s = _metrics.Sample();
        _metricsHost.Children.Clear();
        _metricsHost.Children.Add(Meter("CPU", s.CpuPercent, s.CpuPercent is null ? Loc.T("widgets.measuring") : $"{s.CpuPercent:0} %"));
        _metricsHost.Children.Add(Meter("RAM", s.MemoryPercent, s.MemoryPercent is null ? null : $"{s.MemoryUsedGb:0.0} / {s.MemoryTotalGb:0.0} GB"));
        _metricsHost.Children.Add(Meter("GPU", s.GpuPercent, null));
        _metricsHost.Children.Add(Meter(Loc.T("widgets.disk") + (s.DiskName is null ? "" : " " + s.DiskName), s.DiskFreePercent is null ? null : 100 - s.DiskFreePercent, s.DiskFreePercent is null ? null : Loc.T("widgets.free", $"{s.DiskFreePercent:0} %")));
        if (s.BatteryPercent is not null)
        {
            _metricsHost.Children.Add(Meter(Loc.T("widgets.battery"), s.BatteryPercent, $"{s.BatteryPercent} %" + (s.Charging == true ? " · " + Loc.T("widgets.charging") : "")));
        }
        var net = new TextBlock { Style = UiFactory.S("Orbit.Text.Caption"), Margin = new Thickness(0, 6, 0, 0), Text = Loc.T("widgets.network") + ": " + (s.NetworkUp switch { true => Loc.T("widgets.connected"), false => Loc.T("widgets.disconnected"), _ => Loc.T("widgets.na") }) };
        _metricsHost.Children.Add(net);
    }

    private static UIElement Meter(string label, double? value, string? detail)
    {
        var sp = new StackPanel { Margin = new Thickness(0, 0, 0, 10) };
        var row = new DockPanel();
        var d = new TextBlock { Text = value is null && detail is null ? Loc.T("widgets.na") : detail ?? $"{value:0} %", Style = UiFactory.S("Orbit.Text.Caption") };
        DockPanel.SetDock(d, Dock.Right);
        row.Children.Add(d);
        row.Children.Add(new TextBlock { Text = label, Style = UiFactory.S("Orbit.Text"), FontSize = 12 });
        sp.Children.Add(row);
        var track = new Grid { Height = 4, Margin = new Thickness(0, 5, 0, 0) };
        var bg = new Border { CornerRadius = new CornerRadius(2) };
        bg.SetResourceReference(Border.BackgroundProperty, "Orbit.Brush.Track");
        track.Children.Add(bg);
        if (value is double v)
        {
            var fill = new Border { CornerRadius = new CornerRadius(2), HorizontalAlignment = HorizontalAlignment.Left };
            fill.SetResourceReference(Border.BackgroundProperty, v > 90 ? "Orbit.Brush.Warning" : "Orbit.Brush.Accent");
            track.SizeChanged += (_, _) => fill.Width = Math.Max(0, track.ActualWidth * Math.Clamp(v, 0, 100) / 100);
            track.Children.Add(fill);
        }
        else
        {
            // Unavailable data is shown as an outlined, empty track — never as an invented value.
            bg.Opacity = 0.4;
        }
        sp.Children.Add(track);
        return sp;
    }

    // ------------------------------------------------------------------ notes

    private UIElement BuildNotes()
    {
        var sp = new StackPanel();
        var notes = _host.Config.Widgets.Notes;
        foreach (var n in notes.OrderByDescending(n => n.ModifiedUtc).Take(6))
        {
            var note = n;
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            var stripe = new Border { Width = 3, HorizontalAlignment = HorizontalAlignment.Left, CornerRadius = new CornerRadius(1.5), Background = new SolidColorBrush(ThemeManager.ToColor(n.Color)) };
            row.Children.Add(stripe);
            var box = new TextBox { Text = n.Text, AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, MinHeight = 56, MaxHeight = 160, Margin = new Thickness(10, 0, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            System.Windows.Automation.AutomationProperties.SetName(box, Loc.T("widgets.notes"));
            box.LostKeyboardFocus += (_, _) =>
            {
                if (box.Text == note.Text) return;
                note.Text = box.Text;
                note.ModifiedUtc = DateTimeOffset.UtcNow;
                _host.MarkDirty(); // autosave (debounced, atomic)
            };
            box.ContextMenu = new ContextMenu();
            box.ContextMenu.Items.Add(UiFactory.Menu(Loc.T("common.delete"), () => { notes.Remove(note); _host.MarkDirty(); Rebuild(); }, Glyphs.Delete));
            foreach (var (k, hex) in new[] { ("color.celeste", "#79C9F2"), ("color.amber", "#E3A447"), ("color.mint", "#6FD3A6"), ("color.coral", "#F07C7C"), ("color.titanium", "#A9B6C3") })
            {
                var h = hex;
                box.ContextMenu.Items.Add(UiFactory.Menu(Loc.T(k), () => { note.Color = h; _host.MarkDirty(); Rebuild(); }, null, null, note.Color == hex));
            }
            row.Children.Add(box);
            sp.Children.Add(row);
        }
        var add = UiFactory.Button(Loc.T("widgets.newNote"), () =>
        {
            notes.Add(new QuickNote());
            _host.MarkDirty();
            Rebuild();
        }, "Orbit.Button.Ghost", Glyphs.Add);
        add.HorizontalAlignment = HorizontalAlignment.Left;
        sp.Children.Add(add);
        return sp;
    }

    private void Rebuild()
    {
        if (!IsOpen) return;
        Build();
        Restart();
    }

    // ------------------------------------------------------------------ recent

    private UIElement BuildRecent()
    {
        var sp = new StackPanel();
        var recent = _host.Config.Recent.Take(8).ToList();
        if (recent.Count == 0)
        {
            sp.Children.Add(UiFactory.Text(Loc.T("widgets.recentEmpty"), "Orbit.Text.Caption"));
            return sp;
        }
        foreach (var r in recent)
        {
            var entry = r;
            var b = new Button { Style = UiFactory.S("Orbit.Button.Ghost"), HorizontalContentAlignment = HorizontalAlignment.Left, Padding = new Thickness(6, 4, 6, 4) };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            var icon = IconProvider.Get(r.Target);
            if (icon is not null && r.Kind != ItemKind.SystemTool) row.Children.Add(new Image { Source = icon, Width = 18, Height = 18 });
            else row.Children.Add(UiFactory.Glyph(Glyphs.App, 13, "Orbit.Brush.Accent"));
            row.Children.Add(new TextBlock { Text = r.DisplayName, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 220 });
            b.Content = row;
            b.ToolTip = r.Target;
            b.Click += (_, _) => _host.Launch(new OrbitItem { Kind = entry.Kind, Target = entry.Target, DisplayName = entry.DisplayName });
            sp.Children.Add(b);
        }
        var clear = UiFactory.Button(Loc.T("widgets.clearRecent"), () => { _host.Config.Recent.Clear(); _host.MarkDirty(); Rebuild(); }, "Orbit.Button.Ghost", Glyphs.Delete);
        clear.HorizontalAlignment = HorizontalAlignment.Left;
        clear.Margin = new Thickness(0, 6, 0, 0);
        sp.Children.Add(clear);
        return sp;
    }

    public void Dispose()
    {
        _clockTimer.Stop();
        _metricsTimer.Stop();
    }

    /// <summary>Tiny 7-column grid builder (WPF UniformGrid with fixed columns).</summary>
    private sealed class UniformGrid7
    {
        public System.Windows.Controls.Primitives.UniformGrid Panel { get; } = new() { Columns = 7 };
        public void Add(UIElement e) => Panel.Children.Add(e);
    }
}
