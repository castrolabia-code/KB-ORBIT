using Orbit.Core.Models;

namespace Orbit.Core.Performance;

/// <summary>Concrete rendering budget derived from the performance mode and the user's appearance sliders.</summary>
public sealed record EffectProfile(
    double ShadowBlur,
    double ShadowOpacity,
    double ShadowDepth,
    bool UseBlurredBackdrop,
    double BackdropBlurRadius,
    bool UseGloss,
    double AnimationScale,
    bool AnimationsEnabled,
    bool SoundsAllowed,
    TimeSpan WidgetRefresh)
{
    public static EffectProfile Resolve(PerformanceMode mode, AppearanceSettings a, bool studioSilence = false)
    {
        var depth = a.Depth switch { DepthLevel.Low => 0.5, DepthLevel.High => 1.4, _ => 1.0 };
        var p = mode switch
        {
            PerformanceMode.Eco => new EffectProfile(
                ShadowBlur: 0, ShadowOpacity: 0.25 * a.Shadow, ShadowDepth: 2 * depth,
                UseBlurredBackdrop: false, BackdropBlurRadius: 0, UseGloss: false,
                AnimationScale: 0.6, AnimationsEnabled: !a.ReducedMotion, SoundsAllowed: true,
                WidgetRefresh: TimeSpan.FromSeconds(5)),
            PerformanceMode.Premium => new EffectProfile(
                ShadowBlur: 34 * a.Shadow * depth, ShadowOpacity: 0.55 * a.Shadow, ShadowDepth: 10 * depth,
                UseBlurredBackdrop: a.Blur > 0.05, BackdropBlurRadius: 40 * a.Blur, UseGloss: a.Lighting > 0.05,
                AnimationScale: 1.0, AnimationsEnabled: !a.ReducedMotion, SoundsAllowed: true,
                WidgetRefresh: TimeSpan.FromSeconds(1.5)),
            _ => new EffectProfile(
                ShadowBlur: 22 * a.Shadow * depth, ShadowOpacity: 0.42 * a.Shadow, ShadowDepth: 6 * depth,
                UseBlurredBackdrop: a.Blur > 0.05, BackdropBlurRadius: 24 * a.Blur, UseGloss: a.Lighting > 0.05,
                AnimationScale: 1.0, AnimationsEnabled: !a.ReducedMotion, SoundsAllowed: true,
                WidgetRefresh: TimeSpan.FromSeconds(2)),
        };
        p = p with { AnimationScale = p.AnimationScale / Math.Max(0.25, a.AnimationSpeed) };
        if (studioSilence)
        {
            p = p with
            {
                SoundsAllowed = false,
                AnimationsEnabled = false,
                UseBlurredBackdrop = false,
                ShadowBlur = 0,
                WidgetRefresh = TimeSpan.FromSeconds(10),
            };
        }
        return p;
    }
}
