using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace OverPane;

public partial class PickerWindow : Window
{
    public WindowInfo? Selected { get; private set; }

    private IntPtr _hook;
    private NativeMethods.LowLevelProc? _hookProc;

    public PickerWindow()
    {
        InitializeComponent();
        RefreshList();
    }

    private void RefreshList() => WindowList.ItemsSource = WindowCatalog.GetCapturableWindows();

    private void OnRefresh(object sender, RoutedEventArgs e) => RefreshList();

    private void OnAccept(object sender, MouseButtonEventArgs e) => AcceptSelected();

    private void AcceptSelected()
    {
        if (WindowList.SelectedItem is WindowInfo info)
        {
            Selected = info;
            DialogResult = true;
        }
    }

    private void OnPickByClick(object sender, RoutedEventArgs e)
    {
        _hookProc = HookProc;
        _hook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _hookProc,
            NativeMethods.GetModuleHandle(null), 0);
        if (_hook == IntPtr.Zero) return;
        Hide();
    }

    private IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0 && wParam.ToInt32() == NativeMethods.WM_LBUTTONDOWN)
        {
            var data = Marshal.PtrToStructure<NativeMethods.MSLLHOOKSTRUCT>(lParam);
            var hwnd = NativeMethods.WindowFromPoint(data.pt);
            var root = NativeMethods.GetAncestor(hwnd, NativeMethods.GA_ROOT);
            if (root != IntPtr.Zero)
            {
                NativeMethods.GetWindowThreadProcessId(root, out var pid);
                if ((int)pid != Environment.ProcessId)
                    Dispatcher.BeginInvoke(() => FinishPick(root, pid));
            }
        }
        else if (nCode >= 0 && wParam.ToInt32() == NativeMethods.WM_RBUTTONDOWN)
        {
            Dispatcher.BeginInvoke(CancelPick);
        }
        return NativeMethods.CallNextHookEx(_hook, nCode, wParam, lParam);
    }

    private void FinishPick(IntPtr hwnd, uint pid)
    {
        Unhook();
        var sb = new StringBuilder(512);
        NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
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
            NativeMethods.UnhookWindowsHookEx(_hook);
            _hook = IntPtr.Zero;
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        Unhook();
        base.OnClosed(e);
    }
}
