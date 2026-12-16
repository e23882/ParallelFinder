using System.Windows;

namespace ParallelFinder.App;

/// <summary>光暈的平滑跟隨計算。以經過時間計算，因此 60 Hz 與 144 Hz 螢幕的速度相同。</summary>
internal static class GlowMotion
{
    private const double SettledDistance = 0.5;

    /// <param name="current">目前位置。</param>
    /// <param name="target">目標位置。</param>
    /// <param name="elapsed">距離上一格的時間。</param>
    /// <param name="timeConstant">跟隨的延遲程度，越大越慢。</param>
    public static Point Approach(Point current, Point target, TimeSpan elapsed, TimeSpan timeConstant)
    {
        var remaining = target - current;
        if (remaining.Length <= SettledDistance) return target;
        return current + remaining * (1 - Math.Exp(-elapsed / timeConstant));
    }
}
