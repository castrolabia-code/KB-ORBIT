using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace Orbit.UI;

/// <summary>
/// The motion vocabulary of ORBIT: short (100–300 ms), damped, never bouncy.
/// Respects reduced-motion and performance profiles by collapsing every animation to an instant change.
/// Animations run only during transitions; nothing loops while the desktop is idle.
/// </summary>
public static class Motion
{
    public static bool Enabled { get; set; } = true;
    public static double Scale { get; set; } = 1.0;

    public static readonly IEasingFunction Damped = new CubicEase { EasingMode = EasingMode.EaseOut };
    public static readonly IEasingFunction Pneumatic = new ExponentialEase { EasingMode = EasingMode.EaseOut, Exponent = 5 };
    public static readonly IEasingFunction Symmetric = new SineEase { EasingMode = EasingMode.EaseInOut };

    static Motion()
    {
        ((Freezable)Damped).Freeze();
        ((Freezable)Pneumatic).Freeze();
        ((Freezable)Symmetric).Freeze();
    }

    public static Duration D(double ms) => new(TimeSpan.FromMilliseconds(Enabled ? ms * Scale : 0));

    public static void FadeIn(UIElement e, double ms = 180, double from = 0)
    {
        e.Visibility = Visibility.Visible;
        Animate(e, UIElement.OpacityProperty, from, 1, ms, Damped);
    }

    public static void FadeOut(UIElement e, double ms = 140, Action? done = null, bool collapse = true)
    {
        Animate(e, UIElement.OpacityProperty, null, 0, ms, Damped, () =>
        {
            if (collapse) e.Visibility = Visibility.Collapsed;
            done?.Invoke();
        });
    }

    /// <summary>Hatch-like entrance: slides a few pixels and settles with exponential damping.</summary>
    public static void SlideIn(FrameworkElement e, double dx, double dy, double ms = 240)
    {
        var tt = EnsureTranslate(e);
        e.Visibility = Visibility.Visible;
        Animate(e, UIElement.OpacityProperty, 0, 1, ms * 0.8, Damped);
        if (dx != 0) tt.BeginAnimation(TranslateTransform.XProperty, Make(dx, 0, ms, Pneumatic));
        if (dy != 0) tt.BeginAnimation(TranslateTransform.YProperty, Make(dy, 0, ms, Pneumatic));
    }

    public static void SlideOut(FrameworkElement e, double dx, double dy, double ms = 180, Action? done = null)
    {
        var tt = EnsureTranslate(e);
        if (dx != 0) tt.BeginAnimation(TranslateTransform.XProperty, Make(0, dx, ms, Damped));
        if (dy != 0) tt.BeginAnimation(TranslateTransform.YProperty, Make(0, dy, ms, Damped));
        Animate(e, UIElement.OpacityProperty, null, 0, ms, Damped, () =>
        {
            e.Visibility = Visibility.Collapsed;
            tt.BeginAnimation(TranslateTransform.XProperty, null);
            tt.BeginAnimation(TranslateTransform.YProperty, null);
            done?.Invoke();
        });
    }

    /// <summary>Subtle scale pop for the content that just appeared (panel open, palette open).</summary>
    public static void Settle(FrameworkElement e, double fromScale = 0.97, double ms = 220)
    {
        if (e.RenderTransform is not ScaleTransform st || st.IsFrozen)
        {
            st = new ScaleTransform(1, 1);
            e.RenderTransform = st;
            e.RenderTransformOrigin = new Point(0.5, 0.5);
        }
        st.BeginAnimation(ScaleTransform.ScaleXProperty, Make(fromScale, 1, ms, Pneumatic));
        st.BeginAnimation(ScaleTransform.ScaleYProperty, Make(fromScale, 1, ms, Pneumatic));
    }

    public static void Animate(DependencyObject target, DependencyProperty dp, double? from, double to, double ms, IEasingFunction ease, Action? completed = null)
    {
        var a = Make(from, to, ms, ease);
        if (completed is not null)
        {
            a.Completed += (_, _) => completed();
        }
        if (target is UIElement u) u.BeginAnimation(dp, a);
        else if (target is Animatable an) an.BeginAnimation(dp, a);
    }

    private static DoubleAnimation Make(double? from, double to, double ms, IEasingFunction ease)
    {
        var a = new DoubleAnimation { To = to, Duration = D(ms), EasingFunction = ease, FillBehavior = FillBehavior.HoldEnd };
        if (from.HasValue) a.From = from;
        Timeline.SetDesiredFrameRate(a, 60);
        return a;
    }

    private static TranslateTransform EnsureTranslate(FrameworkElement e)
    {
        if (e.RenderTransform is TranslateTransform t && !t.IsFrozen) return t;
        var n = new TranslateTransform();
        e.RenderTransform = n;
        return n;
    }
}
