namespace ParallelFinder.App;

/// <summary>計算水波底色。整個圖樣朝右下方漂移，同時緩慢變形，所以不會看出重複的圖案。</summary>
internal static class WaveField
{
    /// <summary>每秒漂移的距離，以視窗高度為 1。</summary>
    public const double DriftX = 0.084;
    public const double DriftY = 0.0364;

    /// <summary>整體亮度，1 為原始配色。</summary>
    private const double Brightness = 0.5;

    private readonly record struct Rgb(double R, double G, double B);

    private static readonly Rgb Navy = new(5, 12, 30);
    private static readonly Rgb Cyan = new(0, 40, 50);
    private static readonly Rgb Blue = new(14, 12, 58);
    private static readonly Rgb Teal = new(0, 14, 12);
    private static readonly Rgb Crest = new(4, 9, 12);

    /// <summary>把指定時間的畫面寫入 <paramref name="pixels"/>（Bgr32，長度為寬乘高）。</summary>
    public static void Render(Span<int> pixels, int width, int height, double seconds)
    {
        for (var row = 0; row < height; row++)
        {
            var y = (double)row / height - DriftY * seconds;
            for (var column = 0; column < width; column++)
            {
                var x = (double)column / height - DriftX * seconds;
                pixels[row * width + column] = ColorAt(x, y, seconds);
            }
        }
    }

    private static int ColorAt(double x, double y, double seconds)
    {
        // 先扭曲座標，波紋才會像水面般彎曲，而不是筆直的條紋。變形速度需遠小於漂移，流向才明確
        var u = x + 0.18 * Math.Sin(2.1 * y + 0.126 * seconds);
        var v = y + 0.14 * Math.Sin(2.7 * x - 0.098 * seconds);

        var cyan = Wave(3.1 * u + 1.7 * v);
        var blue = Wave(-1.6 * u + 3.3 * v + 1.4);
        var teal = Wave(2.3 * u + 4.1 * v + 1.5 * Math.Sin(0.9 * u));
        var crest = Wave(9 * u + 6 * v + 1.2 * Math.Sin(3 * v));

        cyan *= cyan;
        blue *= blue;
        teal *= teal;
        crest = crest * crest * crest * crest; // 收窄成波峰的亮紋

        return Pack(Navy.R + Blue.R * blue + Crest.R * crest) << 16
            | Pack(Navy.G + Cyan.G * cyan + Blue.G * blue + Teal.G * teal + Crest.G * crest) << 8
            | Pack(Navy.B + Cyan.B * cyan + Blue.B * blue + Teal.B * teal + Crest.B * crest);
    }

    private static double Wave(double phase) => 0.5 + 0.5 * Math.Sin(phase);

    private static int Pack(double channel) => (int)Math.Clamp(channel * Brightness + 0.5, 0, 255);
}
