using System.Diagnostics;
using System.Text;

namespace OverPane;

public sealed record WindowInfo(IntPtr Hwnd, string Title, string ProcessName)
{
    public override string ToString() => $"{Title}   [{ProcessName}]";
}

public static class WindowCatalog
{
    public static List<WindowInfo> GetCapturableWindows()
    {
        var result = new List<WindowInfo>();
        var selfPid = (uint)Environment.ProcessId;
        NativeMethods.EnumWindows((hwnd, _) =>
        {
            if (!NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
                return true;
            if (NativeMethods.GetWindowTextLength(hwnd) == 0)
                return true;
            var sb = new StringBuilder(512);
            NativeMethods.GetWindowText(hwnd, sb, sb.Capacity);
            var title = sb.ToString().Trim();
            if (title.Length == 0)
                return true;
            if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out var cloaked, sizeof(int)) == 0 && cloaked != 0)
                return true;
            var ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE).ToInt64();
            if ((ex & NativeMethods.WS_EX_TOOLWINDOW) != 0)
                return true;
            NativeMethods.GetWindowThreadProcessId(hwnd, out var pid);
            if (pid == selfPid)
                return true;
            string proc;
            try { proc = Process.GetProcessById((int)pid).ProcessName; }
            catch { proc = "unknown"; }
            result.Add(new WindowInfo(hwnd, title, proc));
            return true;
        }, IntPtr.Zero);
        result.Sort((a, b) => string.Compare(a.Title, b.Title, StringComparison.OrdinalIgnoreCase));
        return result;
    }
}
