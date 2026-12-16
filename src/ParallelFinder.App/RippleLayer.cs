using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;

namespace ParallelFinder.App;

/// <summary>蓋在視窗最上層、不攔截滑鼠的水波圖層。水波播完即移除。</summary>
internal sealed class RippleLayer : Grid
{
    /// <summary>同時播放的上限，避免游標快速掃過時累積過多。</summary>
    private const int MaxActive = 16;

    private static readonly DependencyProperty LayerProperty = DependencyProperty.RegisterAttached(
        "Layer", typeof(RippleLayer), typeof(RippleLayer));

    public RippleLayer()
    {
        IsHitTestVisible = false;
        Loaded += (_, _) => Window.GetWindow(this)?.SetValue(LayerProperty, this);
    }

    /// <summary>找出元素所在視窗的水波圖層，沒有則回傳 null。</summary>
    public static RippleLayer? Find(DependencyObject element) =>
        Window.GetWindow(element)?.GetValue(LayerProperty) as RippleLayer;

    public void Play(WaterRipple ripple)
    {
        // 尊重 Windows 的「動畫效果」設定
        if (!SystemParameters.ClientAreaAnimation || Children.Count >= MaxActive) return;

        Children.Add(ripple);
        var animation = new DoubleAnimation(0, 1, ripple.Duration);
        animation.Completed += (_, _) => Children.Remove(ripple);
        ripple.BeginAnimation(WaterRipple.ProgressProperty, animation);
    }
}
