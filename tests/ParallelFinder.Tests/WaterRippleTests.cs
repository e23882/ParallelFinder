using System.Windows;
using ParallelFinder.App;

namespace ParallelFinder.Tests;

public sealed class WaterRippleTests
{
    [Fact]
    public void Rings_start_one_after_another_and_finish_together()
    {
        Assert.True(WaterRipple.RingPhase(0.1, 0) > 0);
        Assert.Equal(0, WaterRipple.RingPhase(0.1, 1));
        Assert.True(WaterRipple.RingPhase(0.5, 0) > WaterRipple.RingPhase(0.5, 1));
        Assert.All([0, 1, 2], ring => Assert.Equal(1, WaterRipple.RingPhase(1, ring), precision: 6));
    }

    [Theory]
    [InlineData(0, 0, 50)]     // 從左上角進入，要擴散到右下角
    [InlineData(20, 15, 25)]   // 從中心進入
    public void Ripple_reaches_the_farthest_corner(double x, double y, double expected) =>
        Assert.Equal(expected, InwardRipple.FindReach(new Rect(0, 0, 40, 30), new Point(x, y)), precision: 6);

    [Fact]
    public void Reach_is_limited_on_very_wide_inputs() =>
        Assert.Equal(420, InwardRipple.FindReach(new Rect(0, 0, 1600, 100), new Point(0, 0)));
}
