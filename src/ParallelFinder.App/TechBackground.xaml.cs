using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

namespace ParallelFinder.App;

public partial class TechBackground : UserControl
{
    /// <summary>游標光暈的強度，0 為看不見，1 為最明顯。</summary>
    private const double GlowStrength = 0.24;

    private static readonly TimeSpan LeadDelay = TimeSpan.FromMilliseconds(90);
    private static readonly TimeSpan TrailDelay = TimeSpan.FromMilliseconds(320);
    private static readonly TimeSpan MaxFrameTime = TimeSpan.FromMilliseconds(50);
    private static readonly Duration FadeDuration = TimeSpan.FromMilliseconds(450);

    private Point _target;
    private Point _lead;
    private Point _trail;
    private TimeSpan? _lastFrame;
    private bool _isVisible;
    private bool _isRunning;

    public TechBackground()
    {
        InitializeComponent();
        Unloaded += (_, _) => StopFollowing();
    }

    /// <summary>讓光暈流向指定位置（相對於此控制項）。</summary>
    public void MoveGlow(Point position)
    {
        _target = position;
        if (!_isVisible)
        {
            // 游標剛進入視窗：直接在該處淡入，不從舊位置滑過來
            _isVisible = true;
            PlaceGlows(position, position);
            FadeGlow(GlowStrength);
        }

        // 使用者在 Windows 關閉動畫效果時，直接跟隨而不做流動
        if (!SystemParameters.ClientAreaAnimation) PlaceGlows(position, position);
        else StartFollowing();
    }

    public void HideGlow()
    {
        if (!_isVisible) return;
        _isVisible = false;
        FadeGlow(0);
    }

    private void StartFollowing()
    {
        if (_isRunning) return;
        _isRunning = true;
        _lastFrame = null;
        CompositionTarget.Rendering += OnRendering;
    }

    private void StopFollowing()
    {
        if (!_isRunning) return;
        _isRunning = false;
        CompositionTarget.Rendering -= OnRendering;
    }

    private void OnRendering(object? sender, EventArgs e)
    {
        var now = ((RenderingEventArgs)e).RenderingTime;
        if (_lastFrame == now) return; // 同一格可能觸發多次
        var elapsed = _lastFrame is { } last ? now - last : TimeSpan.Zero;
        _lastFrame = now;
        if (elapsed > MaxFrameTime) elapsed = MaxFrameTime;

        PlaceGlows(
            GlowMotion.Approach(_lead, _target, elapsed, LeadDelay),
            GlowMotion.Approach(_trail, _target, elapsed, TrailDelay));
        if (_lead == _target && _trail == _target) StopFollowing(); // 靜止後不再每格重繪
    }

    private void PlaceGlows(Point lead, Point trail)
    {
        _lead = lead;
        _trail = trail;
        LeadPosition.X = lead.X - LeadGlow.Width / 2;
        LeadPosition.Y = lead.Y - LeadGlow.Height / 2;
        TrailPosition.X = trail.X - TrailGlow.Width / 2;
        TrailPosition.Y = trail.Y - TrailGlow.Height / 2;
    }

    private void FadeGlow(double opacity) =>
        GlowLayer.BeginAnimation(OpacityProperty, new DoubleAnimation(opacity, FadeDuration));
}
