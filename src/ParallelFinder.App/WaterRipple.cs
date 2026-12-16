using System.Windows;
using System.Windows.Media;

namespace ParallelFinder.App;

/// <summary>一次水波。由 <see cref="Progress"/> 從 0 到 1 驅動，只重繪自己，不觸發版面配置。</summary>
internal abstract class WaterRipple : FrameworkElement
{
    public static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double), typeof(WaterRipple),
        new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    protected const int RingCount = 3;
    private const double RingDelay = 0.16;

    /// <summary>水波顏色。偏白的淺青色，在藍色按鈕上也看得見。</summary>
    protected static Color WaterColor { get; } = Color.FromRgb(0xC8, 0xF3, 0xFF);

    public double Progress
    {
        get => (double)GetValue(ProgressProperty);
        set => SetValue(ProgressProperty, value);
    }

    public abstract Duration Duration { get; }

    /// <summary>第 <paramref name="ring"/> 圈的進度。每一圈依序晚一點出發，全部在 1 時結束；尚未出發時為 0。</summary>
    internal static double RingPhase(double progress, int ring)
    {
        var start = ring * RingDelay;
        return Math.Clamp((progress - start) / (1 - start), 0, 1);
    }

    /// <summary>先快後慢，像水波逐漸失去力道。</summary>
    internal static double EaseOut(double phase) => 1 - Math.Pow(1 - phase, 2.4);

    protected static Pen CreatePen(double opacity, double thickness)
    {
        var pen = new Pen(CreateBrush(opacity), thickness);
        pen.Freeze();
        return pen;
    }

    protected static SolidColorBrush CreateBrush(double opacity)
    {
        var brush = new SolidColorBrush(WaterColor) { Opacity = opacity };
        brush.Freeze();
        return brush;
    }
}

/// <summary>從控制項外框向外擴散的水波，用於按下按鈕與輸入欄取得焦點。</summary>
internal sealed class OutwardRipple(Rect bounds, double cornerRadius) : WaterRipple
{
    private const double Reach = 26;
    private const double PeakOpacity = 0.6;

    public override Duration Duration { get; } = TimeSpan.FromMilliseconds(800);

    protected override void OnRender(DrawingContext drawingContext)
    {
        for (var ring = 0; ring < RingCount; ring++)
        {
            var phase = RingPhase(Progress, ring);
            if (phase is <= 0 or >= 1) continue;

            var distance = Reach * EaseOut(phase);
            var outline = bounds;
            outline.Inflate(distance, distance);
            var pen = CreatePen(PeakOpacity * (1 - phase) / (ring + 1), 2.2 - 1.4 * phase);
            drawingContext.DrawRoundedRectangle(null, pen, outline, cornerRadius + distance, cornerRadius + distance);
        }
    }
}

/// <summary>從游標進入點往控制項內部擴散的水波，裁切在圓角外框內。</summary>
internal sealed class InwardRipple : WaterRipple
{
    private const double MaxReach = 420;
    private const double PeakRingOpacity = 0.42;
    private const double PeakFillOpacity = 0.12;

    private readonly Point _origin;
    private readonly double _reach;

    public InwardRipple(Rect bounds, double cornerRadius, Point origin)
    {
        _origin = new Point(
            Math.Clamp(origin.X, bounds.Left, bounds.Right), Math.Clamp(origin.Y, bounds.Top, bounds.Bottom));
        _reach = FindReach(bounds, _origin);
        Clip = new RectangleGeometry(bounds, cornerRadius, cornerRadius);
    }

    public override Duration Duration { get; } = TimeSpan.FromMilliseconds(900);

    /// <summary>擴散到最遠的角落為止；很寬的輸入框則限制距離，速度才不會過快。</summary>
    internal static double FindReach(Rect bounds, Point origin)
    {
        var x = Math.Max(origin.X - bounds.Left, bounds.Right - origin.X);
        var y = Math.Max(origin.Y - bounds.Top, bounds.Bottom - origin.Y);
        return Math.Min(Math.Sqrt(x * x + y * y), MaxReach);
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        for (var ring = 0; ring < RingCount; ring++)
        {
            var phase = RingPhase(Progress, ring);
            if (phase is <= 0 or >= 1) continue;

            var radius = _reach * EaseOut(phase);
            var fill = ring == 0 ? CreateBrush(PeakFillOpacity * (1 - phase)) : null;
            var pen = CreatePen(PeakRingOpacity * (1 - phase) / (ring + 1), 1.8);
            drawingContext.DrawEllipse(fill, pen, _origin, radius, radius);
        }
    }
}
