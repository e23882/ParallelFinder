using System.Windows;
using ParallelFinder.App;

namespace ParallelFinder.Tests;

public sealed class GlowMotionTests
{
    private static readonly TimeSpan Delay = TimeSpan.FromMilliseconds(100);

    private static Point Follow(int framesPerSecond, double seconds)
    {
        var position = new Point(0, 0);
        for (var i = 0; i < framesPerSecond * seconds; i++)
            position = GlowMotion.Approach(position, new Point(1000, 500), TimeSpan.FromSeconds(1.0 / framesPerSecond), Delay);
        return position;
    }

    [Fact]
    public void Speed_is_the_same_on_different_refresh_rates()
    {
        Assert.InRange(Follow(60, 0.1).X, 600, 660);
        Assert.Equal(Follow(60, 0.1).X, Follow(240, 0.1).X, tolerance: 1);
    }

    [Fact]
    public void Glow_settles_exactly_on_the_target_so_rendering_can_stop() =>
        Assert.Equal(new Point(1000, 500), Follow(60, 2));
}
