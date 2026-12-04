namespace Orbit.Core.Layout;

public readonly record struct RectD(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;
    public double Bottom => Y + Height;
    public bool IntersectsWith(RectD o) => X < o.Right && o.X < Right && Y < o.Bottom && o.Y < Bottom;
}

public enum GuideOrientation { Vertical, Horizontal }

public readonly record struct Guide(GuideOrientation Orientation, double Position);

public sealed record SnapResult(RectD Rect, IReadOnlyList<Guide> Guides);

/// <summary>Grid snapping, magnetic alignment to neighbours/edges, and bounds clamping.</summary>
public static class MagneticLayout
{
    public static SnapResult Snap(RectD moving, IEnumerable<RectD> others, RectD bounds, double grid, double threshold, double margin, bool snapGrid = true, bool magnetic = true)
    {
        var x = moving.X;
        var y = moving.Y;
        var guides = new List<Guide>();

        if (snapGrid && grid > 0)
        {
            x = Math.Round(x / grid) * grid;
            y = Math.Round(y / grid) * grid;
        }

        if (magnetic && threshold > 0)
        {
            var xs = new List<double> { bounds.X + margin, bounds.Right - margin };
            var ys = new List<double> { bounds.Y + margin, bounds.Bottom - margin };
            foreach (var o in others)
            {
                xs.AddRange([o.X, o.Right, o.Right + margin / 2, o.X - margin / 2]);
                ys.AddRange([o.Y, o.Bottom, o.Bottom + margin / 2, o.Y - margin / 2]);
            }

            (x, var gx) = Attract(moving.X, moving.Width, xs, threshold, x);
            (y, var gy) = Attract(moving.Y, moving.Height, ys, threshold, y);
            if (gx is double vx) guides.Add(new Guide(GuideOrientation.Vertical, vx));
            if (gy is double vy) guides.Add(new Guide(GuideOrientation.Horizontal, vy));
        }

        var r = Clamp(new RectD(x, y, moving.Width, moving.Height), bounds);
        return new SnapResult(r, guides);
    }

    private static (double value, double? guide) Attract(double start, double size, List<double> lines, double threshold, double fallback)
    {
        double best = threshold + 1;
        double result = fallback;
        double? guide = null;
        foreach (var line in lines)
        {
            var dStart = Math.Abs(start - line);
            if (dStart < best) { best = dStart; result = line; guide = line; }
            var dEnd = Math.Abs(start + size - line);
            if (dEnd < best) { best = dEnd; result = line - size; guide = line; }
        }
        return (result, guide);
    }

    /// <summary>Keeps the rectangle fully on screen (shrinking it if it is larger than the bounds).</summary>
    public static RectD Clamp(RectD r, RectD bounds)
    {
        var w = Math.Min(r.Width, bounds.Width);
        var h = Math.Min(r.Height, bounds.Height);
        var x = Math.Clamp(r.X, bounds.X, bounds.Right - w);
        var y = Math.Clamp(r.Y, bounds.Y, bounds.Bottom - h);
        return new RectD(x, y, w, h);
    }

    /// <summary>
    /// Re-maps a layout designed for one work area onto another (resolution, DPI or monitor change),
    /// preserving relative position and keeping everything visible.
    /// </summary>
    public static RectD Adapt(RectD r, RectD from, RectD to)
    {
        if (from.Width <= 0 || from.Height <= 0)
        {
            return Clamp(r, to);
        }
        var sx = to.Width / from.Width;
        var sy = to.Height / from.Height;
        // Sizes scale only when shrinking, so a larger screen does not inflate panels.
        var w = sx < 1 ? r.Width * sx : r.Width;
        var h = sy < 1 ? r.Height * sy : r.Height;
        var cx = (r.X - from.X + r.Width / 2) * sx;
        var cy = (r.Y - from.Y + r.Height / 2) * sy;
        return Clamp(new RectD(to.X + cx - w / 2, to.Y + cy - h / 2, w, h), to);
    }

    /// <summary>Pushes a rectangle down/right until it no longer overlaps others (bounded search).</summary>
    public static RectD AvoidOverlap(RectD r, IReadOnlyList<RectD> others, RectD bounds, double step)
    {
        var candidate = r;
        for (var i = 0; i < 400; i++)
        {
            if (!others.Any(o => o.IntersectsWith(candidate)))
            {
                return candidate;
            }
            var nx = candidate.X + step;
            var ny = candidate.Y;
            if (nx + candidate.Width > bounds.Right)
            {
                nx = bounds.X;
                ny += step;
            }
            if (ny + candidate.Height > bounds.Bottom)
            {
                return Clamp(r, bounds);
            }
            candidate = candidate with { X = nx, Y = ny };
        }
        return Clamp(r, bounds);
    }

    /// <summary>Distributes rectangles in rows with uniform spacing.</summary>
    public static IReadOnlyList<RectD> Distribute(IReadOnlyList<RectD> items, RectD bounds, double gap)
    {
        var result = new List<RectD>(items.Count);
        var x = bounds.X + gap;
        var y = bounds.Y + gap;
        var rowH = 0.0;
        foreach (var it in items)
        {
            if (x + it.Width > bounds.Right - gap && x > bounds.X + gap)
            {
                x = bounds.X + gap;
                y += rowH + gap;
                rowH = 0;
            }
            result.Add(Clamp(new RectD(x, y, it.Width, it.Height), bounds));
            x += it.Width + gap;
            rowH = Math.Max(rowH, it.Height);
        }
        return result;
    }
}
