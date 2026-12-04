using System.Diagnostics;
using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using Orbit.App.Services;
using Orbit.Audio;
using Orbit.Core.Localization;
using Orbit.Core.Models;
using Orbit.Core.Services;
using Orbit.UI;
using Orbit.Windows;

namespace Orbit.App.Views;

public sealed partial class StudioWindow
{
    // ------------------------------------------------------------------ smart organize

    private List<(OrganizeSuggestion Suggestion, CheckBox Box)>? _organizeRows;

    private void BuildOrganize(StackPanel p)
    {
        p.Children.Add(Banner(Loc.T("organize.explain"), "Orbit.Brush.Accent", Glyphs.Shield));
        var scan = UiFactory.Button(Loc.T("organize.scan"), () => { _organizeRows = []; Show("organize"); }, "Orbit.Button.Accent", Glyphs.Search);
        scan.HorizontalAlignment = HorizontalAlignment.Left;
        scan.Margin = new Thickness(0, 4, 0, 12);
        p.Children.Add(scan);
        if (_organizeRows is null) return;

        List<OrbitItem> items;
        try { items = ShortcutScanner.ScanDesktop(); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { items = []; }
        if (items.Count == 0)
        {
            p.Children.Add(UiFactory.Text(Loc.T("organize.empty"), "Orbit.Text.Secondary"));
            return;
        }
        var suggestions = SmartOrganize.Suggest(items);
        _organizeRows = [];
        foreach (var group in suggestions.GroupBy(s => s.Category).OrderBy(g => Array.IndexOf(SmartOrganize.Categories, g.Key)))
        {
            p.Children.Add(Heading(Loc.T("organize.cat." + group.Key) + $"  ·  {group.Count()}"));
            foreach (var s in group)
            {
                var cb = new CheckBox { Content = s.Item.DisplayName, IsChecked = true, ToolTip = s.Item.Target, Margin = new Thickness(0, 2, 0, 2) };
                _organizeRows.Add((s, cb));
                p.Children.Add(cb);
            }
        }
        var apply = UiFactory.Button(Loc.T("organize.apply", _host.ActiveSpace.Name), () =>
        {
            var accepted = _organizeRows.Where(r => r.Box.IsChecked == true).Select(r => r.Suggestion).ToList();
            if (accepted.Count == 0) return;
            var panels = SmartOrganize.BuildPanels(accepted, c => Loc.T("organize.cat." + c));
            Change(() => _host.ActiveSpace.Panels.AddRange(panels), false, false, false, true);
            _host.ShowToast(Loc.T("organize.done", panels.Count));
            _organizeRows = null;
            Show("organize");
        }, "Orbit.Button.Accent", Glyphs.Organize);
        apply.HorizontalAlignment = HorizontalAlignment.Left;
        apply.Margin = new Thickness(0, 14, 0, 0);
        p.Children.Add(apply);
        p.Children.Add(UiFactory.Text(Loc.T("organize.undoHint"), "Orbit.Text.Caption"));
    }

    // ------------------------------------------------------------------ time capsule

    private void BuildCapsules(StackPanel p)
    {
        p.Children.Add(UiFactory.Text(Loc.T("capsule.explain"), "Orbit.Text.Secondary"));
        var bar = new WrapPanel { Margin = new Thickness(0, 10, 0, 12) };
        bar.Children.Add(UiFactory.Button(Loc.T("capsule.create"), () =>
        {
            var name = OrbitDialog.Prompt(Loc.T("capsule.create"), Loc.T("capsule.nameBody"), DateTime.Now.ToString("g", CultureInfo.CurrentCulture));
            if (name is null) return;
            _host.SaveNow();
            _host.Capsules.Create(_host.Config, string.IsNullOrWhiteSpace(name) ? DateTime.Now.ToString("g", CultureInfo.CurrentCulture) : name.Trim());
            _host.Sound.Play(SoundEvents.Save);
            Show("capsule");
        }, "Orbit.Button.Accent", Glyphs.History));
        var imp = UiFactory.Button(Loc.T("capsule.import"), () =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "KB-ORBIT capsule|*" + TimeCapsule.Extension };
            if (dlg.ShowDialog() != true) return;
            try { _host.Capsules.Import(dlg.FileName); _host.Sound.Play(SoundEvents.Confirm); }
            catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException)
            {
                _host.Sound.Play(SoundEvents.Error);
                OrbitDialog.Info(Loc.T("capsule.import"), Loc.T("capsule.invalid"));
            }
            Show("capsule");
        }, "Orbit.Button.Ghost", Glyphs.Add);
        imp.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(imp);
        p.Children.Add(bar);

        var list = _host.Capsules.List();
        if (list.Count == 0) p.Children.Add(UiFactory.Text(Loc.T("capsule.none"), "Orbit.Text.Caption"));
        foreach (var c in list)
        {
            var cap = c;
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            var acts = new StackPanel { Orientation = Orientation.Horizontal };
            acts.Children.Add(UiFactory.Button(Loc.T("capsule.restore"), () => RestoreCapsule(cap), "", Glyphs.Undo));
            acts.Children.Add(UiFactory.IconButton(Glyphs.Edit, Loc.T("capsule.rename"), () =>
            {
                var n = OrbitDialog.Prompt(Loc.T("capsule.rename"), Loc.T("capsule.nameBody"), cap.Name);
                if (string.IsNullOrWhiteSpace(n)) return;
                _host.Capsules.Rename(cap.Id, n.Trim());
                Show("capsule");
            }));
            acts.Children.Add(UiFactory.IconButton("", Loc.T("capsule.export"), () =>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { FileName = SafeName(cap.Name) + TimeCapsule.Extension, Filter = "KB-ORBIT capsule|*" + TimeCapsule.Extension };
                if (dlg.ShowDialog() == true) _host.Capsules.Export(cap.Id, dlg.FileName);
            }));
            acts.Children.Add(UiFactory.IconButton(Glyphs.Delete, Loc.T("common.delete"), () =>
            {
                if (!OrbitDialog.Confirm(Loc.T("capsule.deleteTitle"), Loc.T("capsule.deleteBody", cap.Name), Loc.T("common.delete"), danger: true)) return;
                _host.Capsules.Delete(cap.Id);
                Show("capsule");
            }));
            DockPanel.SetDock(acts, Dock.Right);
            row.Children.Add(acts);
            var g = UiFactory.Glyph(cap.Automatic ? Glyphs.Clock : Glyphs.History, 16, "Orbit.Brush.Accent");
            g.Margin = new Thickness(0, 0, 12, 0);
            DockPanel.SetDock(g, Dock.Left);
            row.Children.Add(g);
            var info = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            info.Children.Add(UiFactory.Text(cap.Name));
            info.Children.Add(UiFactory.Text(cap.CreatedUtc.ToLocalTime().ToString("f", CultureInfo.CurrentCulture) + (cap.Automatic ? "  ·  " + Loc.T("capsule.auto") : ""), "Orbit.Text.Caption"));
            row.Children.Add(info);
            p.Children.Add(row);
        }
    }

    private void RestoreCapsule(CapsuleInfo cap)
    {
        if (!OrbitDialog.Confirm(Loc.T("capsule.restoreTitle"), Loc.T("capsule.restoreBody", cap.Name), Loc.T("capsule.restore"))) return;
        try
        {
            // A safety capsule of the present state is always taken first, so a restore can itself be undone.
            _host.Capsules.Create(_host.Config, Loc.T("capsule.beforeRestore"), automatic: true);
            var cfg = _host.Capsules.Restore(cap.Id);
            _host.ReplaceConfig(cfg);
            _host.Sound.Play(SoundEvents.Unlock);
            ResetBaseline();
            Show("capsule");
        }
        catch (Exception ex) when (ex is InvalidDataException or JsonException or IOException)
        {
            Log.Error("capsule restore failed", ex);
            _host.Sound.Play(SoundEvents.Error);
            OrbitDialog.Info(Loc.T("capsule.restore"), Loc.T("capsule.invalid"));
        }
    }

    private static string SafeName(string s)
    {
        var sb = new StringBuilder();
        foreach (var ch in s) sb.Append(Path.GetInvalidFileNameChars().Contains(ch) ? '_' : ch);
        return sb.ToString();
    }

    // ------------------------------------------------------------------ privacy

    private void BuildPrivacy(StackPanel p)
    {
        var pr = _host.Config.Privacy;
        p.Children.Add(Banner(Loc.T("privacy.local"), "Orbit.Brush.Accent", Glyphs.Shield));
        p.Children.Add(Toggle(Loc.T("privacy.recent"), pr.RecentHistoryEnabled, v => Change(() => { pr.RecentHistoryEnabled = v; if (!v) _host.Config.Recent.Clear(); }, false)));
        p.Children.Add(SliderRow(Loc.T("privacy.limit"), 5, 100, pr.RecentHistoryLimit, v => Change(() => pr.RecentHistoryLimit = (int)Math.Round(v), false), v => $"{v:0}", null, 1));
        var clear = UiFactory.Button(Loc.T("privacy.clear"), () =>
        {
            Change(() => _host.Config.Recent.Clear(), false);
            _host.ShowToast(Loc.T("privacy.cleared"));
        }, "Orbit.Button.Ghost", Glyphs.Delete);
        clear.HorizontalAlignment = HorizontalAlignment.Left;
        p.Children.Add(clear);

        p.Children.Add(Heading(Loc.T("privacy.data")));
        p.Children.Add(Row(Loc.T("privacy.folder"), UiFactory.Text(_host.Paths.Root, "Orbit.Text.Secondary")));
        var bar = new WrapPanel();
        bar.Children.Add(UiFactory.Button(Loc.T("privacy.openFolder"), () => ShellLauncher.OpenFolder(_host.Paths.Root), "", Glyphs.Folder));
        var diag = UiFactory.Button(Loc.T("privacy.diagnostics"), ExportDiagnostics, "Orbit.Button.Ghost", Glyphs.Document);
        diag.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(diag);
        p.Children.Add(bar);
        p.Children.Add(UiFactory.Text(Loc.T("privacy.diagnosticsNote"), "Orbit.Text.Caption"));
    }

    /// <summary>Writes a plain-text report the user can read before sharing. Contains no item paths, notes or history.</summary>
    private void ExportDiagnostics()
    {
        var dlg = new Microsoft.Win32.SaveFileDialog { FileName = "kb-orbit-diagnostics.txt", Filter = "Text|*.txt" };
        if (dlg.ShowDialog() != true) return;
        var sb = new StringBuilder();
        sb.AppendLine(CultureInfo.InvariantCulture, $"KB - ORBIT {AppInfo.Version}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"OS: {Environment.OSVersion} ({(Environment.Is64BitOperatingSystem ? "x64" : "x86")})");
        sb.AppendLine(CultureInfo.InvariantCulture, $".NET: {Environment.Version}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Culture: {CultureInfo.CurrentUICulture.Name}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Safe mode: {_host.SafeMode}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Mode: {_host.Config.Performance.Mode} (effective {_host.EffectiveMode}, auto {_host.Config.Performance.AutoAdapt})");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Theme: {_host.Config.Appearance.ThemeId}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Spaces: {_host.Config.Spaces.Count}, panels: {_host.Config.Spaces.Sum(s => s.Panels.Count)}, items: {_host.Config.Spaces.Sum(s => s.Panels.Sum(x => x.Items.Count))}");
        sb.AppendLine(CultureInfo.InvariantCulture, $"Render tier: {System.Windows.Media.RenderCapability.Tier >> 16}");
        foreach (var m in MonitorService.GetMonitors()) sb.AppendLine(CultureInfo.InvariantCulture, $"Monitor: {m.BoundsPx.Width}x{m.BoundsPx.Height} @ {m.DpiScale * 100:0}% {(m.IsPrimary ? "(primary)" : "")}");
        using (var proc = Process.GetCurrentProcess())
        {
            sb.AppendLine(CultureInfo.InvariantCulture, $"Working set: {proc.WorkingSet64 / 1048576.0:0.0} MB, private: {proc.PrivateMemorySize64 / 1048576.0:0.0} MB");
        }
        sb.AppendLine();
        sb.AppendLine("--- last log lines ---");
        foreach (var line in Log.Tail(200)) sb.AppendLine(line);
        File.WriteAllText(dlg.FileName, sb.ToString());
        ShellLauncher.RevealInExplorer(dlg.FileName);
    }

    // ------------------------------------------------------------------ accessibility

    private void BuildAccessibility(StackPanel p)
    {
        var a = _host.Config.Appearance;
        p.Children.Add(SliderRow(Loc.T("a11y.textScale"), 0.85, 1.6, a.TextScale, v => Change(() => a.TextScale = Math.Round(v, 2), true, false, true, true), v => $"{v * 100:0} %"));
        p.Children.Add(Toggle(Loc.T("a11y.reducedMotion"), a.ReducedMotion, v => Change(() => a.ReducedMotion = v)));
        p.Children.Add(Toggle(Loc.T("a11y.solid"), a.SurfaceOpacity >= 0.99, v => Change(() => a.SurfaceOpacity = v ? 1.0 : 0.86)));
        p.Children.Add(UiFactory.Text(Loc.T("a11y.solidDesc"), "Orbit.Text.Caption"));
        p.Children.Add(Toggle(Loc.T("a11y.hoverSound"), _host.Config.Sound.HoverEnabled, v => Change(() => _host.Config.Sound.HoverEnabled = v, false, true)));
        if (SystemParameters.HighContrast) p.Children.Add(Banner(Loc.T("a11y.highContrast"), "Orbit.Brush.Warning", Glyphs.Warning));
        p.Children.Add(Heading(Loc.T("a11y.keyboard")));
        foreach (var k in new[] { "a11y.k1", "a11y.k2", "a11y.k3", "a11y.k4", "a11y.k5", "a11y.k6" })
        {
            p.Children.Add(UiFactory.Text("•  " + Loc.T(k), "Orbit.Text.Secondary"));
        }
    }

    // ------------------------------------------------------------------ general

    private void BuildGeneral(StackPanel p)
    {
        var cfg = _host.Config;
        p.Children.Add(Row(Loc.T("general.language"), UiFactory.Segment([("es", "Español"), ("en", "English")], cfg.Language, v =>
        {
            Change(() => cfg.Language = v, false);
            Loc.SetLanguage(v);
            App.Instance.RebuildAllViews();
        })));
        var startup = Toggle(Loc.T("general.autostart"), StartupRegistration.IsEnabled(), v =>
        {
            StartupRegistration.Set(v, Environment.ProcessPath ?? string.Empty);
            Change(() => cfg.StartWithWindows = v, false);
        });
        p.Children.Add(startup);
        p.Children.Add(UiFactory.Text(Loc.T("general.autostartDesc"), "Orbit.Text.Caption"));

        p.Children.Add(Heading(Loc.T("general.ghost")));
        var g = cfg.Ghost;
        p.Children.Add(Toggle(Loc.T("ghost.panels"), g.HidePanels, v => Change(() => g.HidePanels = v, false)));
        p.Children.Add(Toggle(Loc.T("ghost.tabs"), g.HideTabs, v => Change(() => g.HideTabs = v, false)));
        p.Children.Add(Toggle(Loc.T("ghost.dock"), g.HideDock, v => Change(() => g.HideDock = v, false)));
        p.Children.Add(Toggle(Loc.T("ghost.widgets"), g.HideWidgets, v => Change(() => g.HideWidgets = v, false)));
        p.Children.Add(Toggle(Loc.T("ghost.doubleClick"), g.DoubleClickToggle, v => Change(() => g.DoubleClickToggle = v, false)));
        p.Children.Add(Banner(Loc.T("ghost.exit", cfg.Hotkeys.Ghost), "Orbit.Brush.Border", Glyphs.Ghost));

        p.Children.Add(Heading(Loc.T("general.maintenance")));
        var bar = new WrapPanel();
        bar.Children.Add(UiFactory.Button(Loc.T("general.welcome"), () => App.Instance.ShowWelcome(), "", Glyphs.Rocket));
        var gallery = UiFactory.Button(Loc.T("general.gallery"), () => new GalleryWindow(_host).Show(), "Orbit.Button.Ghost", Glyphs.Palette);
        gallery.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(gallery);
        var safe = UiFactory.Button(Loc.T("general.safeRestart"), () => App.Instance.Restart("--safe-mode"), "Orbit.Button.Ghost", Glyphs.Shield);
        safe.Margin = new Thickness(8, 0, 0, 0);
        bar.Children.Add(safe);
        p.Children.Add(bar);
        var reset = UiFactory.Button(Loc.T("general.reset"), () =>
        {
            if (!OrbitDialog.Confirm(Loc.T("general.resetTitle"), Loc.T("general.resetBody"), Loc.T("general.reset"), danger: true)) return;
            _host.Capsules.Create(_host.Config, Loc.T("capsule.beforeReset"), automatic: true);
            var fresh = new DefaultConfigFactory(cfg.Language).CreateDefault();
            fresh.FirstRunCompleted = true;
            _host.ReplaceConfig(fresh);
            ResetBaseline();
            Show("general");
        }, "Orbit.Button.Danger", Glyphs.Delete);
        reset.HorizontalAlignment = HorizontalAlignment.Left;
        reset.Margin = new Thickness(0, 14, 0, 0);
        p.Children.Add(reset);
        p.Children.Add(UiFactory.Text(Loc.T("general.resetDesc"), "Orbit.Text.Caption"));
    }

    // ------------------------------------------------------------------ about

    private void BuildAbout(StackPanel p)
    {
        var top = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 18) };
        top.Children.Add(UiFactory.Logo(88));
        var text = new StackPanel { Margin = new Thickness(20, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(UiFactory.Text("KB - ORBIT", "Orbit.Text.Display"));
        text.Children.Add(UiFactory.Text(Loc.T("brand.slogan"), "Orbit.Text.Secondary"));
        text.Children.Add(UiFactory.Text(Loc.T("about.version", AppInfo.Version), "Orbit.Text.Caption"));
        top.Children.Add(text);
        p.Children.Add(top);
        p.Children.Add(UiFactory.Text(Loc.T("about.by"), "Orbit.Text.Overline"));
        p.Children.Add(UiFactory.Text(Loc.T("about.edition"), "Orbit.Text"));
        p.Children.Add(UiFactory.Text(Loc.T("about.license"), "Orbit.Text.Secondary"));
        p.Children.Add(Heading(Loc.T("about.principles")));
        foreach (var k in new[] { "about.p1", "about.p2", "about.p3", "about.p4" })
        {
            p.Children.Add(UiFactory.Text("•  " + Loc.T(k), "Orbit.Text.Secondary"));
        }
        p.Children.Add(Heading(Loc.T("about.thirdParty")));
        p.Children.Add(UiFactory.Text(Loc.T("about.thirdPartyBody"), "Orbit.Text.Caption"));
        p.Children.Add(UiFactory.Text("DESIGNED BY CASTRO LABS", "Orbit.Text.Overline"));
    }
}
