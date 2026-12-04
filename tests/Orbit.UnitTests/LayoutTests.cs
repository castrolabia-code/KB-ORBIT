using Orbit.Core.Layout;

namespace Orbit.UnitTests;

public class LayoutTests
{
    private static readonly RectD Screen = new(0, 0, 1920, 1040);

    [Fact]
    public void Snaps_to_grid()
    {
        var r = MagneticLayout.Snap(new RectD(101, 203, 300, 200), [], Screen, 16, 0, 24, magnetic: false);
        Assert.Equal(96, r.Rect.X);
        Assert.Equal(208, r.Rect.Y);
    }

    [Fact]
    public void Attracts_to_neighbour_edge_and_reports_guide()
    {
        var other = new RectD(500, 100, 300, 200);
        var r = MagneticLayout.Snap(new RectD(805, 300, 200, 100), [other], Screen, 0, 10, 0, snapGrid: false);
        Assert.Equal(800, r.Rect.X);
        Assert.Contains(r.Guides, g => g.Orientation == GuideOrientation.Vertical && g.Position == 800);
    }

    [Fact]
    public void Never_leaves_screen()
    {
        var r = MagneticLayout.Clamp(new RectD(5000, -300, 400, 300), Screen);
        Assert.Equal(1520, r.X);
        Assert.Equal(0, r.Y);
        var big = MagneticLayout.Clamp(new RectD(0, 0, 5000, 5000), Screen);
        Assert.Equal(Screen.Width, big.Width);
    }

    [Fact]
    public void Adapts_from_4k_to_768p_keeping_relative_position()
    {
        var from = new RectD(0, 0, 3840, 2100);
        var to = new RectD(0, 0, 1366, 728);
        var r = MagneticLayout.Adapt(new RectD(3000, 1500, 600, 400), from, to);
        Assert.True(r.Right <= to.Right && r.Bottom <= to.Bottom && r.X >= 0 && r.Y >= 0);
        Assert.True(r.X > to.Width / 2); // still on the right half
    }

    [Fact]
    public void Adapt_to_secondary_monitor_offset()
    {
        var to = new RectD(1920, 0, 1080, 1880); // vertical monitor to the right
        var r = MagneticLayout.Adapt(new RectD(100, 100, 300, 200), Screen, to);
        Assert.True(r.X >= 1920);
    }

    [Fact]
    public void Avoid_overlap_moves_rect()
    {
        var others = new List<RectD> { new(0, 0, 300, 200) };
        var r = MagneticLayout.AvoidOverlap(new RectD(10, 10, 100, 100), others, Screen, 16);
        Assert.False(r.IntersectsWith(others[0]));
    }

    [Fact]
    public void Distribute_wraps_rows()
    {
        var items = Enumerable.Repeat(new RectD(0, 0, 600, 200), 4).ToList();
        var r = MagneticLayout.Distribute(items, Screen, 24);
        Assert.Equal(r[0].Y, r[2].Y);
        Assert.True(r[3].Y > r[0].Y);
    }
}
