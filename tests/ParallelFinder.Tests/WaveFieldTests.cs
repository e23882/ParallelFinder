using ParallelFinder.App;

namespace ParallelFinder.Tests;

public sealed class WaveFieldTests
{
    private const int Width = 160;
    private const int Height = 96;

    private static int[] Frame(double seconds)
    {
        var pixels = new int[Width * Height];
        WaveField.Render(pixels, Width, Height, seconds);
        return pixels;
    }

    /// <summary>把 later 往回移 (dx, dy) 後與 earlier 的平均差異。</summary>
    private static double Difference(int[] earlier, int[] later, int dx, int dy)
    {
        double total = 0;
        var count = 0;
        for (var y = 20; y < Height - 20; y++)
            for (var x = 20; x < Width - 20; x++, count++)
                total += Math.Abs((earlier[y * Width + x] & 0xFF) - (later[(y + dy) * Width + x + dx] & 0xFF));
        return total / count;
    }

    [Fact]
    public void Pattern_drifts_towards_the_lower_right()
    {
        const double seconds = 2;
        var dx = (int)Math.Round(WaveField.DriftX * seconds * Height);
        var dy = (int)Math.Round(WaveField.DriftY * seconds * Height);
        foreach (var start in new[] { 0.0, 37, 600 })
        {
            var (earlier, later) = (Frame(start), Frame(start + seconds));
            var along = Difference(earlier, later, dx, dy);
            Assert.True(along < Difference(earlier, later, 0, 0), $"t={start}");
            Assert.True(along < Difference(earlier, later, -dx, -dy), $"t={start}");
        }
    }

    [Fact]
    public void White_text_stays_readable_at_any_time()
    {
        static double Linear(int channel) =>
            channel / 255.0 is var c && c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4);

        var brightest = Enumerable.Range(0, 60).SelectMany(i => Frame(i * 7.3)).Max(p =>
            0.2126 * Linear(p >> 16 & 0xFF) + 0.7152 * Linear(p >> 8 & 0xFF) + 0.0722 * Linear(p & 0xFF));
        Assert.True(1.05 / (brightest + 0.05) >= 6.5, $"對比 {1.05 / (brightest + 0.05):N1}");
    }
}
