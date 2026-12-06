using System.Text;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Orbit.App.Services;
using Orbit.App.Views;
using Orbit.Core.Services;
using Orbit.Windows;

namespace Orbit.App;

/// <summary>
/// <c>KB-ORBIT.exe --snapshot &lt;dir&gt;</c>: renders the real views (desktop, dock, Studio, Command,
/// gallery, wizard) for every built-in theme into PNG files, using an isolated temporary data folder.
/// Used by CI for visual QA and as a runtime smoke test: any exception fails the run (exit code 3).
/// </summary>
public partial class App
{
    private async void RunSnapshot(string dir)
    {
        var report = new List<object>();
        var failures = 0;
        Directory.CreateDirectory(dir);
        var host = Host;
        var stage = new Window
        {
            WindowStyle = WindowStyle.None,
            ResizeMode = ResizeMode.NoResize,
            ShowInTaskbar = false,
            ShowActivated = false,
            Left = -32000,
            Top = -32000,
            Width = 1920,
            Height = 1080,
            SizeToContent = SizeToContent.Manual,
        };
        stage.Show();
        host.RebuildSearchIndex();
        host.RefreshOrbitEntries();
        await Task.Delay(1500);
        var fakeMonitor = new MonitorInfo("snapshot", new Rect(0, 0, 1920, 1080), new Rect(0, 0, 1920, 1032), 1.0, true);

        async Task Shot(string name, Func<FrameworkElement> build, double w, double h, bool backdrop = false)
        {
            var started = DateTime.UtcNow;
            try
            {
                var el = build();
                var holder = new Grid { Width = w, Height = h };
                // A Canvas parent never constrains or clips its child, so the render is not limited by the runner's screen size.
                var canvas = new Canvas();
                if (backdrop) holder.SetResourceReference(Panel.BackgroundProperty, "Orbit.Brush.Background");
                holder.Children.Add(el);
                stage.Width = w;
                stage.Height = h;
                canvas.Children.Add(holder);
                stage.Content = canvas;
                await Settle();
                holder.Measure(new Size(w, h));
                holder.Arrange(new Rect(0, 0, w, h));
                holder.UpdateLayout();
                await Settle();
                var rtb = new RenderTargetBitmap((int)w, (int)h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(holder);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var fs = File.Create(Path.Combine(dir, name + ".png"))) enc.Save(fs);
                canvas.Children.Clear();
                stage.Content = null;
                report.Add(new { name, ok = true, ms = (DateTime.UtcNow - started).TotalMilliseconds });
            }
            catch (Exception ex)
            {
                failures++;
                Log.Error("snapshot " + name, ex);
                report.Add(new { name, ok = false, error = ex.GetType().Name + ": " + ex.Message, stack = ex.StackTrace });
                stage.Content = null;
            }
        }

        foreach (var theme in host.Themes.Ordered().ToList())
        {
            SetTheme(theme.Id);
            host.Config.Appearance.Depth = theme.DefaultDepth;
            host.ApplyAppearance();
            await Settle();
            var id = theme.Id;
            await Shot($"{id}-desktop", () => new DesktopWindow(host, fakeMonitor).DetachRoot(), 1920, 1032);
            await Shot($"{id}-dock", () => new DockWindow(host).DetachRoot(), 900, 120, backdrop: true);
            await Shot($"{id}-studio-appearance", () => new StudioWindow(host, "appearance").DetachRoot("appearance"), 1120, 760);
            await Shot($"{id}-command", () => new CommandWindow(host).DetachRoot("set"), 720, 520);
            await Shot($"{id}-gallery", () => { var g = GalleryWindow.BuildContent(host); g.Margin = new Thickness(24); return g; }, 1240, 1180, backdrop: true);
        }
        // ORBIT Music and a panel with a personal background, in the default neon theme.
        SetTheme("neon-pulse");
        host.Config.Music.Playlist = ["C:\\Music\\Nova Drive - Midnight Circuit.mp3", "C:\\Music\\Lumen Fields - Aurora Run.flac", "C:\\Music\\Kite Arcade - Satellite Heart.m4a", "C:\\Music\\Echo Valley - Glass Horizon.mp3"];
        host.Config.Music.CurrentIndex = 1;
        host.Config.Music.EqualizerGains = [5, 4, 1, 0, -1, 1, 2, 4, 5, 5];
        host.Config.Music.EqualizerEnabled = true;
        using (var music = new MusicController(host))
        {
            await Shot("music-full", () => new MusicPlayerWindow(music, host).DetachRoot(), 520, 760, backdrop: true);
            await Shot("music-eq", () => new MusicPlayerWindow(music, host).DetachRoot(equalizer: true), 520, 760, backdrop: true);
            host.Config.Music.MiniMode = true;
            await Shot("music-mini", () => new MusicPlayerWindow(music, host).DetachRoot(), 520, 120, backdrop: true);
            host.Config.Music.MiniMode = false;
        }
        // Showcase desktops for product material: extra panels with personal backgrounds.
        var space = host.ActiveSpace;
        var basePanels = space.Panels.ToList();
        if (basePanels.Count > 0)
        {
            var items = basePanels.SelectMany(p => p.Items).ToList();
            Orbit.Core.Models.OrbitPanel Extra(string title, double x, double y, double w, double h, string wall, int take, int skip) => new()
            {
                Title = title, X = x, Y = y, Width = w, Height = h, BackgroundDim = 0.35,
                Background = Path.Combine(OrbitHost.WallpaperDir, wall),
                Items = items.Skip(skip).Take(take).Select(i => i.Clone()).ToList(),
            };
            var extras = new[]
            {
                Extra("Estudio", 48, 300, 520, 300, "neon-synthwave.jpg", 6, 0),
                Extra("Multimedia", 600, 300, 400, 300, "neon-aurora.jpg", 4, 6),
                Extra("Proyectos", 1032, 96, 360, 240, "neon-circuit.jpg", 5, 2),
            };
            space.Panels.AddRange(extras);
            foreach (var t in new[] { "neon-pulse", "cyber-grid", "synthwave" })
            {
                SetTheme(t);
                await Shot($"showcase-{t}", () => new DesktopWindow(host, fakeMonitor).DetachRoot(), 1920, 1032);
            }
            foreach (var x in extras) space.Panels.Remove(x);
            SetTheme("neon-pulse");
        }

        var bgPanel = host.ActiveSpace.Panels.FirstOrDefault();
        if (bgPanel is not null)
        {
            bgPanel.Background = Path.Combine(OrbitHost.WallpaperDir, "neon-circuit.jpg");
            await Shot("desktop-panel-background", () => new DesktopWindow(host, fakeMonitor).DetachRoot(), 1920, 1032);
            bgPanel.Background = null;
        }

        // One pass over every Studio section and wizard step with the default theme.
        SetTheme("orbital-titanium");
        foreach (var (section, _) in StudioWindow.Sections)
        {
            var s = section;
            await Shot($"studio-{s}", () => new StudioWindow(host, s).DetachRoot(s), 1120, 760);
        }
        for (var step = 0; step < 6; step++)
        {
            var st = step;
            await Shot($"welcome-{st}", () => new WelcomeWindow(host).DetachRoot(st), 940, 640);
        }
        host.Config.Appearance.TabPlacement = Orbit.Core.Models.TabPlacement.Left;
        host.ApplyAppearance();
        await Shot("desktop-tabs-left", () => new DesktopWindow(host, fakeMonitor).DetachRoot(), 1920, 1032);
        host.Config.Language = "en";
        Orbit.Core.Localization.Loc.SetLanguage("en");
        host.Config.Appearance.TabPlacement = Orbit.Core.Models.TabPlacement.Top;
        host.ApplyAppearance();
        await Shot("desktop-en", () => new DesktopWindow(host, fakeMonitor).DetachRoot(), 1920, 1032);
        await Shot("studio-sound-en", () => new StudioWindow(host, "sound").DetachRoot("sound"), 1120, 760);

        using (var proc = System.Diagnostics.Process.GetCurrentProcess())
        {
            proc.Refresh();
            report.Add(new { name = "process", workingSetMb = proc.WorkingSet64 / 1048576.0, privateMb = proc.PrivateMemorySize64 / 1048576.0, note = "snapshot process after rendering all views; not representative of idle use" });
        }
        File.WriteAllText(Path.Combine(dir, "snapshot-report.json"), JsonSerializer.Serialize(new { version = AppInfo.Version, failures, shots = report }, new JsonSerializerOptions { WriteIndented = true }), Encoding.UTF8);
        stage.Close();
        try { Directory.Delete(host.Paths.Root, recursive: true); } catch (IOException) { }
        Shutdown(failures == 0 ? 0 : 3);
    }

    private Task Settle() => Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;
}
