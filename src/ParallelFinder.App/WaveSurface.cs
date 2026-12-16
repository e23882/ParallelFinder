using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace ParallelFinder.App;

/// <summary>
/// 流動的水波底色。以低解析度計算後由顯示卡平滑放大，因此幾乎不佔 CPU。
/// 視窗最小化時暫停；Windows 關閉動畫效果或沒有硬體加速時，只顯示靜態畫面。
/// </summary>
internal sealed class WaveSurface : Image
{
    private const int PixelWidth = 96;
    private const int PixelHeight = 60;
    private const int HardwareTierShift = 16;
    private static readonly TimeSpan FrameInterval = TimeSpan.FromMilliseconds(33);

    private readonly WriteableBitmap _bitmap = new(PixelWidth, PixelHeight, 96, 96, PixelFormats.Bgr32, null);
    private readonly int[] _pixels = new int[PixelWidth * PixelHeight];
    private readonly Stopwatch _clock = new();
    private readonly DispatcherTimer _timer;
    private Window? _window;

    public WaveSurface()
    {
        Source = _bitmap;
        Stretch = Stretch.Fill;
        RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.Linear);
        _timer = new DispatcherTimer(DispatcherPriority.Render) { Interval = FrameInterval };
        _timer.Tick += (_, _) => DrawFrame();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
        DrawFrame();
    }

    private static bool CanAnimate =>
        SystemParameters.ClientAreaAnimation && RenderCapability.Tier >> HardwareTierShift > 0;

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        _window = Window.GetWindow(this);
        if (_window is not null) _window.StateChanged += OnWindowStateChanged;
        UpdateRunning();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        if (_window is not null) _window.StateChanged -= OnWindowStateChanged;
        _window = null;
        UpdateRunning();
    }

    private void OnWindowStateChanged(object? sender, EventArgs e) => UpdateRunning();

    private void UpdateRunning()
    {
        if (CanAnimate && _window is { WindowState: not WindowState.Minimized })
        {
            _clock.Start();
            _timer.Start();
        }
        else
        {
            _clock.Stop();
            _timer.Stop();
        }
    }

    private void DrawFrame()
    {
        WaveField.Render(_pixels, PixelWidth, PixelHeight, _clock.Elapsed.TotalSeconds);
        _bitmap.WritePixels(new Int32Rect(0, 0, PixelWidth, PixelHeight), _pixels, PixelWidth * sizeof(int), 0);
    }
}
