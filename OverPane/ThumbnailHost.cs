using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace OverPane;

/// <summary>
/// HwndHost that owns a real child window. The DWM thumbnail renders into it,
/// and its window messages are forwarded to subscribers so clicks/keys can be
/// relayed to the mirrored source window.
/// </summary>
public sealed class ThumbnailHost : HwndHost
{
    public readonly record struct ChildMessage(uint Msg, IntPtr WParam, IntPtr LParam);

    private static readonly NativeMethods.WndProcDelegate s_wndProc = StaticWndProc;
    private static readonly Dictionary<IntPtr, ThumbnailHost> s_hosts = new();
    private static bool s_classRegistered;

    public event Action<ChildMessage>? MessageReceived;

    public IntPtr ChildHwnd { get; private set; }

    protected override HandleRef BuildWindowCore(HandleRef hwndParent)
    {
        EnsureClass();
        ChildHwnd = NativeMethods.CreateWindowEx(
            0, "OverPaneThumbView", string.Empty,
            NativeMethods.WS_CHILD | NativeMethods.WS_VISIBLE | NativeMethods.WS_CLIPSIBLINGS,
            0, 0, 16, 16,
            hwndParent.Handle, IntPtr.Zero,
            NativeMethods.GetModuleHandle(null), IntPtr.Zero);
        s_hosts[ChildHwnd] = this;
        return new HandleRef(this, ChildHwnd);
    }

    protected override void DestroyWindowCore(HandleRef hwnd)
    {
        s_hosts.Remove(hwnd.Handle);
        NativeMethods.DestroyWindow(hwnd.Handle);
    }

    private static void EnsureClass()
    {
        if (s_classRegistered) return;
        var wc = new NativeMethods.WNDCLASSEX
        {
            cbSize = (uint)Marshal.SizeOf<NativeMethods.WNDCLASSEX>(),
            lpfnWndProc = Marshal.GetFunctionPointerForDelegate(s_wndProc),
            hInstance = NativeMethods.GetModuleHandle(null),
            hCursor = NativeMethods.LoadCursor(IntPtr.Zero, 32512),
            lpszClassName = "OverPaneThumbView",
        };
        NativeMethods.RegisterClassEx(ref wc);
        s_classRegistered = true;
    }

    private static IntPtr StaticWndProc(IntPtr hwnd, uint msg, IntPtr wParam, IntPtr lParam)
    {
        if (s_hosts.TryGetValue(hwnd, out var host))
            host.MessageReceived?.Invoke(new ChildMessage(msg, wParam, lParam));
        return NativeMethods.DefWindowProc(hwnd, msg, wParam, lParam);
    }
}
