using System.Windows;
using System.Windows.Controls.Primitives;
using System.Windows.Input;

namespace ParallelFinder.App;

/// <summary>
/// 附加屬性：為控制項加上水波互動。
/// 游標進入時從進入點往內擴散；按下按鈕或輸入欄取得焦點時從外框向外擴散。
/// </summary>
public static class Ripple
{
    public static readonly DependencyProperty IsEnabledProperty = DependencyProperty.RegisterAttached(
        "IsEnabled", typeof(bool), typeof(Ripple), new PropertyMetadata(false, OnIsEnabledChanged));

    /// <summary>水波外框的圓角，應與控制項外觀一致。</summary>
    public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.RegisterAttached(
        "CornerRadius", typeof(double), typeof(Ripple), new PropertyMetadata(0.0));

    /// <summary>實際呈現水波的元素。無框輸入欄需指定外層的卡片；未指定時為控制項本身。</summary>
    public static readonly DependencyProperty SurfaceProperty = DependencyProperty.RegisterAttached(
        "Surface", typeof(FrameworkElement), typeof(Ripple), new PropertyMetadata(null));

    public static bool GetIsEnabled(DependencyObject element) => (bool)element.GetValue(IsEnabledProperty);
    public static void SetIsEnabled(DependencyObject element, bool value) => element.SetValue(IsEnabledProperty, value);
    public static double GetCornerRadius(DependencyObject element) => (double)element.GetValue(CornerRadiusProperty);
    public static void SetCornerRadius(DependencyObject element, double value) => element.SetValue(CornerRadiusProperty, value);
    public static FrameworkElement? GetSurface(DependencyObject element) => (FrameworkElement?)element.GetValue(SurfaceProperty);
    public static void SetSurface(DependencyObject element, FrameworkElement? value) => element.SetValue(SurfaceProperty, value);

    private static void OnIsEnabledChanged(DependencyObject element, DependencyPropertyChangedEventArgs e)
    {
        if (element is not FrameworkElement target) return;

        // 按鈕在按下時觸發，其他（輸入欄）在取得焦點時觸發。
        // 使用 GotFocus 而非鍵盤焦點，切換回視窗時才不會無故觸發
        var activation = target is ButtonBase ? ButtonBase.ClickEvent : UIElement.GotFocusEvent;
        target.MouseEnter -= OnMouseEnter;
        target.RemoveHandler(activation, (RoutedEventHandler)OnActivated);
        if (e.NewValue is not true) return;
        target.MouseEnter += OnMouseEnter;
        target.AddHandler(activation, (RoutedEventHandler)OnActivated, handledEventsToo: true);
    }

    private static void OnMouseEnter(object sender, MouseEventArgs e) =>
        Play((FrameworkElement)sender, (bounds, radius, layer) => new InwardRipple(bounds, radius, e.GetPosition(layer)));

    private static void OnActivated(object sender, RoutedEventArgs e) =>
        Play((FrameworkElement)sender, (bounds, radius, _) => new OutwardRipple(bounds, radius));

    private static void Play(FrameworkElement element, Func<Rect, double, RippleLayer, WaterRipple> create)
    {
        var surface = GetSurface(element) ?? element;
        if (!surface.IsVisible || RippleLayer.Find(surface) is not { } layer) return;

        var bounds = surface.TransformToVisual(layer).TransformBounds(new Rect(surface.RenderSize));
        layer.Play(create(bounds, GetCornerRadius(surface), layer));
    }
}
