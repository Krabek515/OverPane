using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using static OverPane.NativeMethods;

namespace OverPane;

/// <summary>
/// Transparent topmost window that draws a Paint-style dashed selection
/// rectangle above the video window while cropping. The DWM thumbnail would
/// overwrite anything painted directly onto the video window, so the rubber
/// band lives on its own layered window.
/// </summary>
public sealed class MarqueeOverlay : Window
{
    public MarqueeOverlay()
    {
        WindowStyle = WindowStyle.None;
        AllowsTransparency = true;
        Background = System.Windows.Media.Brushes.Transparent;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        IsHitTestVisible = false;
        Content = new System.Windows.Shapes.Rectangle
        {
            Stroke = System.Windows.Media.Brushes.White,
            StrokeThickness = 1.5,
            StrokeDashArray = new DoubleCollection { 4, 3 },
            Fill = new SolidColorBrush(System.Windows.Media.Color.FromArgb(28, 255, 255, 255)),
        };
        SourceInitialized += (_, _) =>
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            EnsureTopmost();
            var ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(_hwnd, GWL_EXSTYLE,
                new IntPtr(ex | WS_EX_TRANSPARENT | WS_EX_NOACTIVATE));
        };
    }

    private IntPtr _hwnd;

    /// <summary>The video window re-asserts topmost constantly — re-assert the
    /// marquee too or the selection rect sinks below the video mid-drag.</summary>
    public void EnsureTopmost()
    {
        if (_hwnd != IntPtr.Zero)
            SetWindowPos(_hwnd, new IntPtr(-1), 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);   // HWND_TOPMOST
    }
}
