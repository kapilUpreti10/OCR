using ScreenRegionOcr.Models;
using Xunit;

namespace ScreenRegionOcr.Tests;

public class ScreenRegionTests
{
    [Fact]
    public void FromCorners_normalises_a_reverse_drag()
    {
        var region = ScreenRegion.FromCorners(300, 400, 100, 120);

        Assert.Equal(new ScreenRegion(100, 120, 200, 280), region);
    }

    [Fact]
    public void FromCorners_preserves_a_forward_drag()
    {
        var region = ScreenRegion.FromCorners(100, 120, 300, 400);

        Assert.Equal(new ScreenRegion(100, 120, 200, 280), region);
    }

    [Fact]
    public void Negative_origin_is_allowed_for_multi_monitor_layouts()
    {
        var region = new ScreenRegion(-1920, -200, 800, 600);

        Assert.False(region.IsEmpty);
        Assert.Equal(-1120, region.Right);
        Assert.Equal(400, region.Bottom);
        Assert.Equal(480_000, region.Area);
    }

    [Fact]
    public void IsEmpty_is_true_when_either_extent_is_zero()
    {
        Assert.True(new ScreenRegion(0, 0, 0, 0).IsEmpty);
        Assert.True(new ScreenRegion(0, 0, 100, 0).IsEmpty);
        Assert.True(new ScreenRegion(0, 0, 0, 100).IsEmpty);
        Assert.True(ScreenRegion.Empty.IsEmpty);

        Assert.False(new ScreenRegion(0, 0, 1, 1).IsEmpty);
    }

    [Fact]
    public void Contains_uses_half_open_edges()
    {
        var region = new ScreenRegion(10, 10, 100, 50);

        Assert.True(region.Contains(10, 10));
        Assert.True(region.Contains(109, 59));
        Assert.False(region.Contains(110, 10));
        Assert.False(region.Contains(10, 60));
        Assert.False(region.Contains(5, 25));
    }

    [Fact]
    public void ToString_is_readable()
    {
        var region = new ScreenRegion(5, 6, 100, 200);

        Assert.Equal("(5,6) 100x200", region.ToString());
    }
}