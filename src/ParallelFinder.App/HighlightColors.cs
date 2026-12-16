using System.Windows.Media;

namespace ParallelFinder.App;

/// <summary>符合處的標記顏色。固定用深色字，深色主題下才看得清楚。</summary>
internal static class HighlightColors
{
    public static Brush Background { get; } = CreateFrozen(Color.FromRgb(0xFF, 0xF1, 0x8A));
    public static Brush Foreground => Brushes.Black;

    private static SolidColorBrush CreateFrozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
