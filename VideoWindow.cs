using System.Runtime.InteropServices;
using static OverPane.NativeMethods;

namespace OverPane;

/// <summary>
/// Raw top-level Win32 window that hosts the DWM thumbnail. Created with
/// WS_EX_LAYERED so SetLayeredWindowAttributes gives real see-through alpha,
/// and clipped with SetWindowRgn for rounded corners. Owned by the WPF window
/// so it follows it in z-order; it is positioned exactly over the mirror area.
/// Mouse input arriving here is forwarded to subscribers for relay to the
/// mirrored source window.
/// </summary>
public sealed class VideoWindow
{
    public readonly record struct ChildMessage(uint Msg, IntPtr WParam, IntPtr LParam);

    private static readonly WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly Dictionary<IntPtr, VideoWindow> s_hosts = new();
    private static bool s_classRegistered;

    public event Action<ChildMessage>? MessageReceived;

    public IntPtr Hwnd { get; private set; }
    private RECT? _marquee;

    /// <summary>Shows or clears a Paint-style rubber-band rect (video client coords).</summary>
    internal void SetMarquee(RECT? r)
    {
        _marquee = r;
        InvalidateRect(Hwnd, IntPtr.Zero, true);
    }

    public void Create(IntPtr ownerHwnd)
    {
        EnsureClass();
        Hwnd = CreateWindowEx(
            (uint)(WS_EX_LAYERED | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_TRANSPARENT),
            "OverPaneVideoView", string.Empty,
            WS_POPUP,
            0, 0, 16, 16,
            ownerHwnd, IntPtr.Zero,
            GetModuleHandle(null), IntPtr.Zero);
        s_hosts[Hwnd] = this;
        SetWindowPos(Hwnd, new IntPtr(-1), 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);   // HWND_TOPMOST; starts hidden until a source is picked
    }

    public void SetBounds(int x, int y, int w, int h)
    {
        SetWindowPos(Hwnd, IntPtr.Zero, x, y, w, h, SWP_NOZORDER | SWP_NOACTIVATE);
        var rgn = CreateRoundRectRgn(0, 0, w + 1, h + 1, 14, 14);
        SetWindowRgn(Hwnd, rgn, true);
    }

    public void SetTopmost() =>
        SetWindowPos(Hwnd, new IntPtr(-1), 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

    public void SetAlpha(double opacity) =>
        SetLayeredWindowAttributes(Hwnd, 0, (byte)Math.Clamp(opacity * 255, 0, 255), LWA_ALPHA);

    public void SetClickThrough(bool ghost) =>
        SetExStyleFlags(WS_EX_TRANSPARENT | WS_EX_NOACTIVATE, ghost);

    private void SetExStyleFlags(long flags, bool set)
    {
        var ex = GetWindowLongPtr(Hwnd, GWL_EXSTYLE).ToInt64();
        var next = set ? ex | flags : ex & ~flags;
        if (next != ex) SetWindowLongPtr(Hwnd, GWL_EXSTYLE, new IntPtr(next));
    }

    public void SetVisible(bool visible) =>
        ShowWindow(Hwnd, visible ? SW_SHOWNOACTIVATE : SW_HIDE);

    public void Destroy()
    {
        if (Hwnd == IntPtr.Zero) return;
        s_hosts.Remove(Hwnd);
        DestroyWindow(Hwnd);
        Hwnd = IntPtr.Zero;
    }

    private static void EnsureClass()
    {
        if (s_classRegistered) return;
        var wc = new WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc),
            hInstance = GetModuleHandle(null),
            hCursor = LoadCursor(IntPtr.Zero, 32512),
            lpszClassName = "OverPaneVideoView",
        };
        RegisterClassEx(ref wc);
        s_classRegistered = true;
    }

    private static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (s_hosts.TryGetValue(hwnd, out var host))
        {
            if (msg == 0x000F)   // WM_PAINT — draw the marquee over the thumbnail
            {
                var ps = new PAINTSTRUCT();
                var hdc = BeginPaint(hwnd, out ps);
                if (host._marquee is { } r && r.Right > r.Left && r.Bottom > r.Top)
                {
                    SetROP2(hdc, 7);   // R2_XORPEN — visible over any content
                    var pen = CreatePen(0, 1, 0x00FFFFFF);
                    var oldPen = SelectObject(hdc, pen);
                    var oldBrush = SelectObject(hdc, GetStockObject(5));   // NULL_BRUSH
                    Rectangle(hdc, r.Left, r.Top, r.Right, r.Bottom);
                    SelectObject(hdc, oldPen);
                    SelectObject(hdc, oldBrush);
                    DeleteObject(pen);
                }
                EndPaint(hwnd, ref ps);
                return IntPtr.Zero;
            }
            host.MessageReceived?.Invoke(new ChildMessage(msg, wParam, lParam));
        }
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }
}
