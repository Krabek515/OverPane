using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static OverPane.NativeMethods;

namespace OverPane;

public sealed class PickerItem
{
    public required WindowInfo Info { get; init; }
    public ImageSource? Icon { get; init; }
    public string Title => Info.Title;
    public string Process => Info.ProcessName;
}

public partial class PickerWindow : Window
{
    public WindowInfo? Selected { get; private set; }

    private IntPtr _hook;
    private LowLevelProc? _hookProc;
    private static ImageSource? s_defaultIcon;

    public PickerWindow()
    {
        InitializeComponent();
        RefreshList();
    }

    private void RefreshList() =>
        WindowList.ItemsSource = WindowCatalog.GetCapturableWindows()
            .Select(w => new PickerItem { Info = w, Icon = GetWindowIcon(w.Hwnd) ?? DefaultIcon() })
            .ToList();

    private static ImageSource DefaultIcon()
    {
        s_defaultIcon ??= Imaging.CreateBitmapSourceFromHIcon(
            SystemIcons.Application.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
        return s_defaultIcon;
    }

    private static ImageSource? GetWindowIcon(IntPtr hwnd)
    {
        var hIcon = SendMessage(hwnd, WM_GETICON, (IntPtr)ICON_SMALL2, IntPtr.Zero);
        if (hIcon == IntPtr.Zero) hIcon = SendMessage(hwnd, WM_GETICON, (IntPtr)ICON_BIG, IntPtr.Zero);
        if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(hwnd, GCLP_HICONSM);
        if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(hwnd, GCLP_HICON);
        if (hIcon == IntPtr.Zero) return null;
        return Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
    }

    private void OnRefresh(object sender, RoutedEventArgs e) => RefreshList();

    private void OnAccept(object sender, MouseButtonEventArgs e) => AcceptSelected();

    private void AcceptSelected()
    {
        if (WindowList.SelectedItem is PickerItem item)
        {
            Selected = item.Info;
            DialogResult = true;
        }
    }

    private void OnPickByClick(object sender, RoutedEventArgs e)
    {
        _hookProc = HookProc;
        _hook = SetWindowsHookEx(WH_MOUSE_LL, _hookProc, GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero) return;
        Hide();
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam.ToInt32() == WM_LBUTTONDOWN)
        {
            var data = Marshal.PtrToStructure<MSLLHOOKSTRUCT>(lParam);
            var hwnd = WindowFromPoint(data.pt);
            var root = GetAncestor(hwnd, GA_ROOT);
            if (root != IntPtr.Zero)
            {
                GetWindowThreadProcessId(root, out var pid);
                if ((int)pid != Environment.ProcessId)
                    Dispatcher.BeginInvoke(() => FinishPick(root, pid));
            }
        }
        else if (nCode >= 0 && wParam.ToInt32() == WM_RBUTTONDOWN)
        {
            Dispatcher.BeginInvoke(CancelPick);
        }
        return CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void FinishPick(IntPtr hwnd, uint pid)
    {
        Unhook();
        var sb = new StringBuilder(512);
        GetWindowText(hwnd, sb, sb.Capacity);
        string proc;
        try { proc = Process.GetProcessById((int)pid).ProcessName; }
        catch { proc = "unknown"; }
        Selected = new WindowInfo(hwnd, sb.ToString(), proc);
        DialogResult = true;
    }

    private void CancelPick()
    {
        Unhook();
        Show();
        Activate();
    }

    private void Unhook()
    {
        if (_hook != IntPtr.Zero)
        {
            UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        Unhook();
        base.OnClosed(e);
    }
}
