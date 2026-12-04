using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;

namespace Orbit.App.Views;

/// <summary>Small helpers that build design-system controls from code with the right styles and tokens.</summary>
public static class UiFactory
{
    public static Style S(string key) => (Style)Application.Current.FindResource(key);

    public static TextBlock Text(string text, string style = "Orbit.Text", double? size = null)
    {
        var t = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };
        t.Style = S(style);
        if (size.HasValue) t.FontSize = size.Value;
        return t;
    }

    public static TextBlock Glyph(string glyph, double size = 16, string? brushKey = null)
    {
        var t = new TextBlock { Text = glyph, FontSize = size };
        t.Style = S("Orbit.Glyph");
        if (brushKey is not null) t.SetResourceReference(TextBlock.ForegroundProperty, brushKey);
        return t;
    }

    public static Button Button(string text, Action onClick, string style = "", string? glyph = null)
    {
        var b = new Button();
        if (style.Length > 0) b.Style = S(style);
        if (glyph is null)
        {
            b.Content = text;
        }
        else
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(Glyph(glyph, 13));
            sp.Children.Add(new TextBlock { Text = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            b.Content = sp;
        }
        System.Windows.Automation.AutomationProperties.SetName(b, text);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static Button IconButton(string glyph, string tooltip, Action onClick, double size = 32)
    {
        var b = new Button { Content = glyph, ToolTip = tooltip, Width = size, Height = size };
        b.Style = S("Orbit.Button.Icon.Button");
        System.Windows.Automation.AutomationProperties.SetName(b, tooltip);
        b.Click += (_, _) => onClick();
        return b;
    }

    public static Border Divider() => new() { Style = S("Orbit.Divider") };

    public static MenuItem Menu(string header, Action onClick, string? glyph = null, string? gesture = null, bool isChecked = false)
    {
        var m = new MenuItem { Header = header, InputGestureText = gesture ?? string.Empty, IsChecked = isChecked };
        if (glyph is not null) m.Icon = Glyph(glyph, 13, "Orbit.Brush.TextSecondary");
        m.Click += (_, _) => onClick();
        return m;
    }

    /// <summary>A segmented control bound to an enum-like set of options.</summary>
    public static Border Segment<T>(IEnumerable<(T Value, string Label)> options, T current, Action<T> onChange)
    {
        var host = new Border { Style = S("Orbit.SegmentHost") };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        var group = "seg" + Guid.NewGuid().ToString("N");
        foreach (var (value, label) in options)
        {
            var rb = new RadioButton { Content = label, GroupName = group, IsChecked = EqualityComparer<T>.Default.Equals(value, current) };
            rb.Style = S("Orbit.Segment");
            rb.Checked += (_, _) => onChange(value);
            sp.Children.Add(rb);
        }
        host.Child = sp;
        return host;
    }

    public static ContentControl Card(UIElement content, Thickness? padding = null)
    {
        var c = new ContentControl { Content = content, Style = S("Orbit.Card") };
        if (padding.HasValue) c.Padding = padding.Value;
        return c;
    }

    public static Image Logo(double size) => new()
    {
        Source = new System.Windows.Media.Imaging.BitmapImage(new Uri("pack://application:,,,/KB-ORBIT;component/Assets/orbit-isotype-256.png")),
        Width = size,
        Height = size,
        SnapsToDevicePixels = true,
    };

    public static void SetBrush(FrameworkElement e, DependencyProperty dp, string key) => e.SetResourceReference(dp, key);

    public static Brush Brush(string key) => (Brush)Application.Current.FindResource(key);
}
