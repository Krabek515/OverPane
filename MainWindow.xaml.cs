using System.Drawing;
using System.Windows;
using System.Windows.Forms;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using static OverPane.NativeMethods;
using Application = System.Windows.Application;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using MouseEventArgs = System.Windows.Input.MouseEventArgs;

namespace OverPane;

public partial class MainWindow : Window
{
    private const int HotkeyShowHide = 1;
    private const int HotkeyToggle = 2;
    private const int HotkeyToggleBackup = 3;   // Ctrl+Alt+M, always active
    private const int HotkeyCinema = 4;
    private const int HotkeyHold = 5;
    private const int ResizeBorder = 12;

    private readonly AppSettings _settings = AppSettings.Load();
    private NotifyIcon? _tray;
    private ToolStripMenuItem? _menuShowHide;
    private ToolStripMenuItem? _menuModeControl;
    private ToolStripMenuItem? _menuModeHidden;
    private ToolStripMenuItem? _menuModeGhost;
    private ToolStripMenuItem? _menuSettings;
    private ToolStripMenuItem? _menuExit;

    private IntPtr _hwnd;
    private readonly VideoWindow _video = new();
    private IntPtr _thumb;
    private IntPtr _sourceHwnd;
    private IntPtr _lastForeground;
    private enum OverlayMode { Control, Hidden, Ghost }
    private OverlayMode _mode = OverlayMode.Control;
    private bool _settingsOpen;
    private readonly HotkeyHook _hotkeys = new();
    private readonly System.Windows.Threading.DispatcherTimer _sync = new()
        { Interval = TimeSpan.FromMilliseconds(500) };
    private bool _cropMode;
    private bool _cropDragging;

    private RECT _sourceSize;
    private RECT _crop;
    private RECT _destRect;
    private RECT _cropBeforeMode;
    private RECT _cropAtDragStart;
    private RECT _destRectAtDragStart;
    private System.Windows.Point _cropAnchor;
    private MarqueeOverlay? _marquee;
    private bool _sourceIconic;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnSourceInitialized(object sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
        var st = GetWindowLongPtr(_hwnd, GWL_STYLE).ToInt64();
        SetWindowLongPtr(_hwnd, GWL_STYLE, new IntPtr(st | WS_THICKFRAME));

        if (_settings.RestoreState)
        {
            Left = _settings.Left;
            Top = _settings.Top;
            Width = _settings.Width;
            Height = _settings.Height;
        }

        Loc.SetLanguage(_settings.Language);

        _video.Create(_hwnd);
        _video.MessageReceived += OnVideoMessage;
        _hotkeys.ComboPressed += OnHotkeyCombo;
        _hotkeys.ComboHeld += OnHoldKey;
        LocationChanged += (_, _) => UpdateVideoBounds();
        SizeChanged += (_, _) => UpdateVideoBounds();
        PreviewKeyDown += OnKeyForward;
        PreviewKeyUp += OnKeyForward;
        _sync.Tick += OnSyncTick;
        _sync.Start();

        ApplyMode(OverlayMode.Control);
        RebindHotkeys();
        InitTray();
        ApplyLanguage();
        SetOverlayOpacity(_settings.Opacity);

        Loaded += (_, _) =>
        {
            SetOverlayOpacity(_settings.Opacity);
            UpdateVideoBounds();
            TryReattachSource();
        };
    }

    // ---------- mode switching ----------

    /// <summary>Three overlay modes: Control — UI + input, Hidden — input
    /// without any UI, Ghost — click-through. UI is Hidden (never Collapsed)
    /// so the mirror area keeps the same geometry and the image never jumps.</summary>
    private void ApplyMode(OverlayMode m)
    {
        _mode = m;
        var ghost = m == OverlayMode.Ghost;
        var showUi = m == OverlayMode.Control;
        _cropMode = false;
        _cropDragging = false;
        ApplyClickThrough(ghost);
        Toolbar.Visibility = showUi ? Visibility.Visible : Visibility.Hidden;
        BottomBar.Visibility = showUi ? Visibility.Visible : Visibility.Hidden;
        Chrome.BorderThickness = new Thickness(0);   // no chrome frame in any mode
        if (ghost)
        {
            var fg = _lastForeground;
            _lastForeground = IntPtr.Zero;
            if (fg != IntPtr.Zero) SetForegroundWindow(fg);
        }
        else
        {
            _lastForeground = GetForegroundWindow();
            Activate();
            if (_thumb != IntPtr.Zero) Keyboard.Focus(MirrorArea);
            UpdateStatus();
        }
        UpdateTrayMenu();
        UpdateVideoBounds();
    }

    /// <summary>Main hotkey: Control ⇄ Ghost (from Hidden it returns the UI).
    /// Cinema hotkey toggles between the two UI-less modes: Ghost ⇄ Hidden.</summary>
    private void ToggleGhost() =>
        ApplyMode(_mode == OverlayMode.Control ? OverlayMode.Ghost : OverlayMode.Control);

    private void ToggleHidden() =>
        ApplyMode(_mode == OverlayMode.Hidden ? OverlayMode.Ghost : OverlayMode.Hidden);

    private void ApplyClickThrough(bool ghost)
    {
        SetExStyleFlags(_hwnd, WS_EX_TRANSPARENT | WS_EX_NOACTIVATE, ghost);
        if (_video.Hwnd != IntPtr.Zero) _video.SetClickThrough(ghost && !_holdInteract);
    }

    private static void SetExStyleFlags(IntPtr hwnd, long flags, bool set)
    {
        var ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
        var next = set ? ex | flags : ex & ~flags;
        if (next == ex) return;
        SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(next));
        SetWindowPos(hwnd, IntPtr.Zero, 0, 0, 0, 0,
            SWP_NOMOVE | SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE | SWP_FRAMECHANGED);
    }

    // ---------- window proc: hotkeys + resize ----------

    private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == WM_NCHITTEST && _mode != OverlayMode.Ghost)
        {
            var p = new POINT { X = LoWord(lParam), Y = HiWord(lParam) };
            ScreenToClient(_hwnd, ref p);
            GetClientRect(_hwnd, out var rc);
            const int e = ResizeBorder;
            bool l = p.X < e, r = p.X >= rc.Width - e, t = p.Y < e, b = p.Y >= rc.Height - e;
            var ht = (l, t, r, b) switch
            {
                (true, true, _, _) => HTTOPLEFT,
                (_, true, true, _) => HTTOPRIGHT,
                (true, _, _, true) => HTBOTTOMLEFT,
                (_, _, true, true) => HTBOTTOMRIGHT,
                (true, _, _, _) => HTLEFT,
                (_, _, true, _) => HTRIGHT,
                (_, true, _, _) => HTTOP,
                (_, _, _, true) => HTBOTTOM,
                _ => 0,
            };
            if (ht != 0)
            {
                handled = true;
                return new IntPtr(ht);
            }
        }
        return IntPtr.Zero;
    }

    public void ToggleVisibility()
    {
        if (IsVisible) { Hide(); _video.SetVisible(false); }
        else
        {
            Show();
            _video.SetVisible(_thumb != IntPtr.Zero);
            _video.SetTopmost();   // restore z-order — it can sink below the main window on re-show
            UpdateVideoBounds();
            if (_mode != OverlayMode.Ghost) Activate();
        }
        UpdateTrayMenu();
    }

    // ---------- hotkeys (configurable, low-level hook) ----------

    internal void RebindHotkeys()
    {
        _hotkeys.SetCombo(HotkeyShowHide, _settings.HideModifiers, _settings.HideKey);
        _hotkeys.SetCombo(HotkeyToggle, _settings.HotkeyModifiers, _settings.HotkeyKey);
        _hotkeys.SetCombo(HotkeyToggleBackup, MOD_CONTROL | MOD_ALT, (uint)'M');
        _hotkeys.SetCombo(HotkeyCinema, _settings.CinemaModifiers, _settings.CinemaKey);
        _hotkeys.SetHoldCombo(HotkeyHold, _settings.HoldModifiers, _settings.HoldKey);
    }

    private bool _holdInteract;

    /// <summary>Hold-to-interact: while the hold key is down a ghost-mode
    /// mirror temporarily accepts clicks (and wheel changes opacity);
    /// releasing it returns the overlay to pure click-through.</summary>
    private void OnHoldKey(int id, bool held)
    {
        if (id != HotkeyHold) return;
        Dispatcher.BeginInvoke(() =>
        {
            _holdInteract = held;
            if (_mode == OverlayMode.Ghost && _video.Hwnd != IntPtr.Zero)
                _video.SetClickThrough(!held);
        });
    }

    private void OnHotkeyCombo(int id)
    {
        if (_settingsOpen) return;
        switch (id)
        {
            case HotkeyShowHide:
                ToggleVisibility();
                break;
            case HotkeyToggle:
            case HotkeyToggleBackup:
                ToggleGhost();
                break;
            case HotkeyCinema:
                ToggleHidden();
                break;
        }
    }

    internal string ToggleHotkeyName() => HotkeyName(_settings.HotkeyModifiers, _settings.HotkeyKey);
    internal string HideHotkeyName() => HotkeyName(_settings.HideModifiers, _settings.HideKey);
    internal string CinemaHotkeyName() => HotkeyName(_settings.CinemaModifiers, _settings.CinemaKey);
    internal string HoldHotkeyName() => HotkeyName(_settings.HoldModifiers, _settings.HoldKey);

    private static string HotkeyName(uint modifiers, uint vk)
    {
        var mods = new List<string>();
        if ((modifiers & MOD_CONTROL) != 0) mods.Add("Ctrl");
        if ((modifiers & MOD_ALT) != 0) mods.Add("Alt");
        if ((modifiers & 0x0004) != 0) mods.Add("Shift");   // MOD_SHIFT
        if ((modifiers & 0x0008) != 0) mods.Add("Win");     // MOD_WIN
        var key = KeyInterop.KeyFromVirtualKey((int)vk);
        mods.Add(key == Key.None ? $"VK 0x{vk:X}" : key.ToString());
        return string.Join("+", mods);
    }

    // ---------- opacity ----------

    /// <summary>Only the video window fades (real see-through alpha via
    /// SetLayeredWindowAttributes); the WPF chrome stays readable at 100%.</summary>
    internal void SetOverlayOpacity(double opacity)
    {
        _settings.Opacity = opacity;
        Opacity = opacity;                              // fade the whole overlay: chrome + video
        if (_video.Hwnd != IntPtr.Zero) _video.SetAlpha(opacity);
    }

    private void OnGripResize(object sender, MouseButtonEventArgs e) =>
        SendMessage(_hwnd, WM_NCLBUTTONDOWN, (IntPtr)HTBOTTOMRIGHT, IntPtr.Zero);

    /// <summary>Self-healing sync: re-asserts topmost, video bounds/alpha, and
    /// follows source window resizes — runs every 500 ms.</summary>
    private void OnSyncTick(object? sender, EventArgs e)
    {
        // browsers launched at any moment get the anti-occlusion flag for free
        if (++_browserScan >= 8)
        {
            _browserScan = 0;
            System.Threading.Tasks.Task.Run(ScanBrowsers);
        }
        if (_hwnd == IntPtr.Zero || _video.Hwnd == IntPtr.Zero || !IsVisible) return;
        if (_cropDragging) return;   // any window op mid-stroke can drop the marquee behind the video
        if (!_settingsOpen)   // a modal dialog is up: let it stay above the video window
        {
            SetWindowPos(_hwnd, new IntPtr(-1), 0, 0, 0, 0,
                SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);   // stay topmost
            _video.SetTopmost();
        }
        UpdateVideoBounds();
        _video.SetAlpha(_settings.Opacity);
        if (_thumb != IntPtr.Zero && _sourceHwnd != IntPtr.Zero)
        {
            GetClientRect(_sourceHwnd, out var sz);
            // minimized/collapsed sources report a ~0 client rect — keep the
            // last good crop instead of clamping it to nothing
            if (!IsIconic(_sourceHwnd) && sz.Width >= 32 && sz.Height >= 32
                && (sz.Width != _sourceSize.Width || sz.Height != _sourceSize.Height))
            {
                _sourceSize = sz;
                _crop.Left = Clamp(_crop.Left, 0, sz.Width);
                _crop.Top = Clamp(_crop.Top, 0, sz.Height);
                _crop.Right = Clamp(_crop.Right, _crop.Left + 1, sz.Width);
                _crop.Bottom = Clamp(_crop.Bottom, _crop.Top + 1, sz.Height);
                UpdateVideoBounds();
            }
        }
        if (_sourceHwnd != IntPtr.Zero)
        {
            var iconic = IsIconic(_sourceHwnd);
            if (iconic != _sourceIconic)
            {
                _sourceIconic = iconic;   // minimized sources stop drawing — the mirror freezes
                UpdateStatus();           // on its last frame until restored
            }
        }
    }

    /// <summary>Sizes the raw video window to the image itself — aspect-fit of
    /// the crop inside the mirror area — so there is no black letterbox: the
    /// space around the image is simply absent window (see-through).</summary>
    private void UpdateVideoBounds()
    {
        if (_video.Hwnd == IntPtr.Zero || !IsLoaded) return;
        var src = PresentationSource.FromVisual(this);
        if (src?.CompositionTarget is null) return;
        var toDev = src.CompositionTarget.TransformToDevice;
        var tl = MirrorArea.PointToScreen(new System.Windows.Point(0, 0));
        var areaW = MirrorArea.ActualWidth * toDev.M11;
        var areaH = MirrorArea.ActualHeight * toDev.M22;

        double vw = areaW, vh = areaH, vx = tl.X, vy = tl.Y;
        if (_thumb != IntPtr.Zero && _crop.Width > 0 && _crop.Height > 0)
        {
            var fit = Math.Min(areaW / _crop.Width, areaH / _crop.Height);
            vw = Math.Max(1, _crop.Width * fit);
            vh = Math.Max(1, _crop.Height * fit);
            vx = tl.X + (areaW - vw) / 2;
            vy = tl.Y + (areaH - vh) / 2;
        }
        _video.SetBounds((int)vx, (int)vy, Math.Max(1, (int)vw), Math.Max(1, (int)vh));
        UpdateThumbProps();
    }

    // ---------- tray ----------

    private void InitTray()
    {
        var menu = new ContextMenuStrip();
        _menuShowHide = new ToolStripMenuItem(Loc.TrayHide, null, (_, _) => ToggleVisibility());
        _menuModeControl = new ToolStripMenuItem(Loc.ModeControl, null, (_, _) => ApplyMode(OverlayMode.Control));
        _menuModeHidden = new ToolStripMenuItem(Loc.ModeHidden, null, (_, _) => ApplyMode(OverlayMode.Hidden));
        _menuModeGhost = new ToolStripMenuItem(Loc.ModeGhost, null, (_, _) => ApplyMode(OverlayMode.Ghost));
        _menuSettings = new ToolStripMenuItem(Loc.Settings, null, (_, _) => OpenSettings());
        _menuExit = new ToolStripMenuItem(Loc.TrayExit, null, (_, _) => Close());
        menu.Items.AddRange(new ToolStripItem[]
        {
            _menuShowHide, new ToolStripSeparator(),
            _menuModeControl, _menuModeHidden, _menuModeGhost,
            new ToolStripSeparator(), _menuSettings, _menuExit,
        });

        Icon icon;
        using (var s = Application.GetResourceStream(new Uri("pack://application:,,,/icon.ico")).Stream)
            icon = new Icon(s);

        _tray = new NotifyIcon
        {
            Icon = icon,
            Text = "OverPane",
            Visible = true,
            ContextMenuStrip = menu,
        };
        _tray.DoubleClick += (_, _) => ToggleVisibility();
        UpdateTrayMenu();
    }

    private void UpdateTrayMenu()
    {
        if (_menuShowHide is null) return;
        _menuShowHide.Text = IsVisible ? Loc.TrayHide : Loc.TrayShow;
        if (_menuModeControl is not null)
        {
            _menuModeControl.Checked = _mode == OverlayMode.Control;
            _menuModeHidden!.Checked = _mode == OverlayMode.Hidden;
            _menuModeGhost!.Checked = _mode == OverlayMode.Ghost;
        }
    }

    // ---------- mirror engine ----------

    private void SetMirrorSource(WindowInfo info)
    {
        if (IsIconic(info.Hwnd))
            SendMessage(info.Hwnd, WM_SYSCOMMAND, (IntPtr)SC_RESTORE, IntPtr.Zero);

        if (_thumb != IntPtr.Zero)
        {
            DwmUnregisterThumbnail(_thumb);
            _thumb = IntPtr.Zero;
        }
        _sourceHwnd = info.Hwnd;
        _sourceProc = info.ProcessName;

        if (DwmRegisterThumbnail(_video.Hwnd, _sourceHwnd, out _thumb) != 0)
        {
            _sourceHwnd = IntPtr.Zero;
            StatusText.Text = Loc.CannotMirror;
            return;
        }

        GetClientRect(_sourceHwnd, out _sourceSize);
        _crop = _sourceSize;
        // same source as last run → bring back its saved crop
        if (_settings.RestoreState && _settings.LastSourceTitle == info.Title
            && _settings.CropRight - _settings.CropLeft >= 16
            && _settings.CropBottom - _settings.CropTop >= 16)
        {
            var saved = new RECT
            {
                Left = Clamp(_settings.CropLeft, 0, _sourceSize.Width),
                Top = Clamp(_settings.CropTop, 0, _sourceSize.Height),
                Right = Clamp(_settings.CropRight, 0, _sourceSize.Width),
                Bottom = Clamp(_settings.CropBottom, 0, _sourceSize.Height),
            };
            if (saved.Width >= 16 && saved.Height >= 16) _crop = saved;
        }
        _settings.LastSourceTitle = info.Title;
        Chrome.Background = System.Windows.Media.Brushes.Transparent;
        MirrorArea.Visibility = Visibility.Visible;
        EmptyHint.Visibility = Visibility.Collapsed;
        UpdateVideoBounds();
        _video.SetAlpha(_settings.Opacity);
        _video.SetVisible(true);
        UpdateThumbProps();
        if (_mode != OverlayMode.Ghost) Keyboard.Focus(MirrorArea);
        UpdateStatus();
        EnsureBrowserFlag(info);
    }

    private static readonly string[] ChromiumNames =
        { "chrome", "msedge", "brave", "opera", "opera_gx", "vivaldi", "yandex", "arc" };

    private static bool IsChromium(string processName) =>
        ChromiumNames.Contains(processName.ToLowerInvariant());

    private readonly object _relaunchLock = new();
    private readonly HashSet<string> _relaunching = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _relaunchAttempts = new(StringComparer.OrdinalIgnoreCase);
    private int _browserScan;
    private string _sourceProc = "";

    /// <summary>Picked a Chromium browser without the anti-occlusion flag —
    /// relaunch it silently (session is restored) and re-attach.</summary>
    private void EnsureBrowserFlag(WindowInfo info)
    {
        if (!IsChromium(info.ProcessName) || BrowserAlreadyHasFlag(info.ProcessName)) return;
        var name = info.ProcessName.ToLowerInvariant();
        lock (_relaunchLock)
        {
            if (!_relaunching.Add(name)) return;
            _relaunchAttempts[name] = _relaunchAttempts.GetValueOrDefault(name) + 1;
        }
        RelaunchBrowser(name, reattach: true);
    }

    /// <summary>Runs on a worker thread every few seconds: any supported
    /// browser launched while OverPane is alive gets restarted with the
    /// anti-occlusion flag automatically. Capped per browser per session so
    /// a deliberately flagless launch can still win.</summary>
    private void ScanBrowsers()
    {
        foreach (var name in ChromiumNames)
        {
            try
            {
                if (System.Diagnostics.Process.GetProcessesByName(name).Length == 0) continue;
                if (BrowserAlreadyHasFlag(name)) continue;
                lock (_relaunchLock)
                {
                    var n = _relaunchAttempts.GetValueOrDefault(name);
                    if (_relaunching.Contains(name) || n >= 2) continue;
                    _relaunchAttempts[name] = n + 1;
                    _relaunching.Add(name);
                }
                RelaunchBrowser(name, reattach: false);
            }
            catch { }
        }
    }

    /// <summary>True when some process of this browser already runs with the
    /// anti-occlusion flag — no restart needed in that case.</summary>
    private static bool BrowserAlreadyHasFlag(string processName)
    {
        try
        {
            using var q = new System.Management.ManagementObjectSearcher(
                "SELECT CommandLine FROM Win32_Process WHERE Name = '" +
                processName.Replace("'", "") + ".exe'");
            foreach (var o in q.Get())
                if ((o["CommandLine"] as string ?? "")
                        .Contains("disable-backgrounding-occluded-windows", StringComparison.OrdinalIgnoreCase))
                    return true;
        }
        catch { }
        return false;
    }

    private void RelaunchBrowser(string name, bool reattach)
    {
        string exe;
        try
        {
            exe = System.Diagnostics.Process.GetProcessesByName(name)
                .Select(x => { try { return x.MainModule?.FileName; } catch { return null; } })
                .FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? "";
        }
        catch { exe = ""; }
        if (string.IsNullOrEmpty(exe)) { lock (_relaunchLock) _relaunching.Remove(name); return; }

        Dispatcher.BeginInvoke(() => StatusText.Text = Loc.RestartingBrowser);
        System.Threading.Tasks.Task.Run(() =>
        {
          try
          {
            // graceful close of every browser window first (saves the session)
            var pids = System.Diagnostics.Process.GetProcessesByName(name)
                .Select(x => x.Id).ToHashSet();
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out var wpid);
                if (pids.Contains((int)wpid)) PostMessage(h, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
                return true;
            }, IntPtr.Zero);

            var deadline = Environment.TickCount64 + 8000;
            Func<bool> anyAlive = () => System.Diagnostics.Process.GetProcessesByName(name).Length > 0;
            while (Environment.TickCount64 < deadline && anyAlive())
                System.Threading.Thread.Sleep(200);
            foreach (var x in System.Diagnostics.Process.GetProcessesByName(name))
            {
                try { if (!x.HasExited) x.Kill(); } catch { }
            }

            System.Threading.Thread.Sleep(1000);
            try
            {
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(
                    exe, "--disable-backgrounding-occluded-windows --restore-last-session"));
            }
            catch { }

            if (reattach)
            {
                // attach to the new window as soon as it appears
                var until = Environment.TickCount64 + 20000;
                while (Environment.TickCount64 < until)
                {
                    var nw = WindowCatalog.GetCapturableWindows().FirstOrDefault(w =>
                        w.ProcessName.Equals(name, StringComparison.OrdinalIgnoreCase));
                    if (nw is not null)
                    {
                        Dispatcher.BeginInvoke(() => SetMirrorSource(nw));
                        break;
                    }
                    System.Threading.Thread.Sleep(500);
                }
            }
          }
          finally { lock (_relaunchLock) _relaunching.Remove(name); }
        });
    }

    private void TryReattachSource()
    {
        if (!_settings.RestoreState || string.IsNullOrWhiteSpace(_settings.LastSourceTitle)) return;
        var match = WindowCatalog.GetCapturableWindows()
            .FirstOrDefault(w => w.Title == _settings.LastSourceTitle);
        if (match is not null) SetMirrorSource(match);
    }

    private void UpdateThumbProps()
    {
        if (_thumb == IntPtr.Zero || _video.Hwnd == IntPtr.Zero) return;
        GetClientRect(_video.Hwnd, out var host);
        if (host.Width <= 0 || host.Height <= 0 || _crop.Width <= 0 || _crop.Height <= 0) return;

        // the video window is already sized to the image — fill it entirely;
        // bleed 1 px past the edges so no unpainted black frame can appear
        _destRect = new RECT { Left = -1, Top = -1, Right = host.Width + 1, Bottom = host.Height + 1 };

        var props = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_RECTSOURCE | DWM_TNP_VISIBLE |
                      DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = _destRect,
            rcSource = _crop,
            fVisible = true,
            fSourceClientAreaOnly = true,
        };
        DwmUpdateThumbnailProperties(_thumb, ref props);
    }

    private void OnMirrorSizeChanged(object sender, SizeChangedEventArgs e) => UpdateVideoBounds();

    // ---------- input forwarding + crop ----------

    private void OnVideoMessage(VideoWindow.ChildMessage m)
    {
        if (_mode == OverlayMode.Ghost && !_holdInteract) return;
        if (_cropMode)
        {
            HandleCropMessage(m);
            return;
        }
        if (_thumb == IntPtr.Zero || _sourceHwnd == IntPtr.Zero) return;

        if (m.Msg == WM_LBUTTONDOWN)
            Dispatcher.BeginInvoke(() => Keyboard.Focus(MirrorArea));

        switch ((int)m.Msg)
        {
            case WM_LBUTTONDOWN:
            case WM_LBUTTONUP:
            case WM_RBUTTONDOWN:
            case WM_RBUTTONUP:
            case WM_MBUTTONDOWN:
            case WM_MBUTTONUP:
                var (sx, sy) = LocalToSource(LoWord(m.LParam), HiWord(m.LParam));
                PostMessage(_sourceHwnd, m.Msg, (IntPtr)ModifierFlags(m.Msg), MakeLParam(sx, sy));
                break;
            case WM_MOUSEMOVE:
            {
                var (mx, my) = LocalToSource(LoWord(m.LParam), HiWord(m.LParam));
                PostMessage(_sourceHwnd, WM_MOUSEMOVE, (IntPtr)ModifierFlags(0), MakeLParam(mx, my));
                break;
            }
            case WM_MOUSEWHEEL:
            {
                // hold key + wheel = opacity control instead of scrolling
                if (_holdInteract)
                {
                    var delta = (short)(((long)m.WParam >> 16) & 0xFFFF);
                    if (delta != 0)
                        SetOverlayOpacity(Math.Clamp(
                            _settings.Opacity + (delta > 0 ? 0.05 : -0.05), 0.1, 1.0));
                    break;
                }
                var (wx, wy) = LocalToSource(LoWord(m.LParam), HiWord(m.LParam));
                var sp = new POINT { X = wx, Y = wy };
                ClientToScreen(_sourceHwnd, ref sp);
                PostMessage(_sourceHwnd, WM_MOUSEWHEEL, m.WParam, MakeLParam(sp.X, sp.Y));
                break;
            }
        }
    }

    private void OnKeyForward(object sender, KeyEventArgs e)
    {
        if (_mode == OverlayMode.Ghost && !_holdInteract) return;
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (_cropMode)
        {
            if (e.IsDown && key == Key.Escape) { EndCrop(cancel: true); e.Handled = true; }
            return;
        }
        if (_thumb == IntPtr.Zero || _sourceHwnd == IntPtr.Zero) return;
        if (!ReferenceEquals(Keyboard.FocusedElement, MirrorArea)) return;
        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);
        if (vk == 0) return;
        var scan = MapVirtualKey(vk, 0) << 16;
        var lParam = (IntPtr)(1u | scan | (e.IsDown ? 0u : 0xC0000000u));
        PostMessage(_sourceHwnd, e.IsDown ? (uint)WM_KEYDOWN : (uint)WM_KEYUP, (IntPtr)vk, lParam);
    }

    private (int x, int y) LocalToSource(int cx, int cy)
    {
        var nx = _destRect.Width > 0 ? (cx - _destRect.Left) / (double)_destRect.Width : 0;
        var ny = _destRect.Height > 0 ? (cy - _destRect.Top) / (double)_destRect.Height : 0;
        return (_crop.Left + (int)(nx * _crop.Width), _crop.Top + (int)(ny * _crop.Height));
    }

    private static int ModifierFlags(uint msg)
    {
        var mk = 0;
        if ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0) mk |= MK_LBUTTON;
        if ((GetAsyncKeyState(VK_RBUTTON) & 0x8000) != 0) mk |= MK_RBUTTON;
        if ((GetAsyncKeyState(VK_MBUTTON) & 0x8000) != 0) mk |= MK_MBUTTON;
        if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0) mk |= MK_SHIFT;
        if ((GetAsyncKeyState(VK_CONTROL) & 0x8000) != 0) mk |= MK_CONTROL;
        switch (msg)
        {
            case WM_LBUTTONDOWN: mk |= MK_LBUTTON; break;
            case WM_LBUTTONUP: mk &= ~MK_LBUTTON; break;
            case WM_RBUTTONDOWN: mk |= MK_RBUTTON; break;
            case WM_RBUTTONUP: mk &= ~MK_RBUTTON; break;
            case WM_MBUTTONDOWN: mk |= MK_MBUTTON; break;
            case WM_MBUTTONUP: mk &= ~MK_MBUTTON; break;
        }
        return mk;
    }

    // ---------- crop ----------

    private void OnBeginCrop(object sender, RoutedEventArgs e)
    {
        if (_thumb == IntPtr.Zero)
        {
            StatusText.Text = Loc.PickFirst;
            return;
        }
        _cropMode = true;
        _cropBeforeMode = _crop;
        StatusText.Text = Loc.CropHint;
    }

    private void OnResetCrop(object sender, RoutedEventArgs e)
    {
        if (_thumb == IntPtr.Zero) return;
        _crop = _sourceSize;
        _cropMode = false;
        _cropDragging = false;
        SaveCropRect();
        UpdateVideoBounds();
        UpdateStatus();
    }

    private void SaveCropRect()
    {
        _settings.CropLeft = _crop.Left;
        _settings.CropTop = _crop.Top;
        _settings.CropRight = _crop.Right;
        _settings.CropBottom = _crop.Bottom;
    }

    private void HandleCropMessage(VideoWindow.ChildMessage m)
    {
        if (m.Msg != WM_MOUSEMOVE)
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(AppSettings.DataDir, "debug.log"),
                $"crop msg=0x{m.Msg:X} drag={_cropDragging}\n"); } catch { }
        switch ((int)m.Msg)
        {
            case WM_LBUTTONDOWN:
                _cropDragging = true;
                SetCapture(_video.Hwnd);   // keep receiving the drag past the window edge
                _cropAnchor = new System.Windows.Point(LoWord(m.LParam), HiWord(m.LParam));
                _cropAtDragStart = _crop;
                _destRectAtDragStart = _destRect;
                break;
            case WM_MOUSEMOVE when _cropDragging:
            {
                var cur = new System.Windows.Point(LoWord(m.LParam), HiWord(m.LParam));
                ShowMarquee(_cropAnchor, cur);
                break;
            }
            case WM_LBUTTONUP when _cropDragging:
            {
                var cur = new System.Windows.Point(LoWord(m.LParam), HiWord(m.LParam));
                _cropDragging = false;   // clear BEFORE ReleaseCapture: it fires
                ReleaseCapture();        // WM_CAPTURECHANGED synchronously and the
                HideMarquee();           // re-grab handler must see drag as finished
                var (x1, y1) = FrozenToSource(_cropAnchor);
                var (x2, y2) = FrozenToSource(cur);
                var crop = new RECT
                {
                    Left = Clamp((int)Math.Min(x1, x2), 0, _sourceSize.Width),
                    Top = Clamp((int)Math.Min(y1, y2), 0, _sourceSize.Height),
                    Right = Clamp((int)Math.Max(x1, x2), 0, _sourceSize.Width),
                    Bottom = Clamp((int)Math.Max(y1, y2), 0, _sourceSize.Height),
                };
                if (crop.Width >= 16 && crop.Height >= 16)
                {
                    _crop = crop;
                    _cropMode = false;
                    SaveCropRect();
                    UpdateVideoBounds();
                    UpdateStatus();
                }
                break;   // a bare click keeps crop mode — just try dragging again
            }
            case WM_RBUTTONDOWN:
                EndCrop(cancel: true);
                break;
            case WM_CAPTURECHANGED when _cropDragging:
                if ((GetAsyncKeyState(VK_LBUTTON) & 0x8000) != 0)
                    SetCapture(_video.Hwnd);   // somebody stole the stroke — take it back
                else
                {
                    _cropDragging = false;     // released outside — end the stroke cleanly
                    HideMarquee();
                }
                break;
        }
    }

    private void ShowMarquee(System.Windows.Point a, System.Windows.Point b)
    {
        _marquee ??= new MarqueeOverlay();
        GetWindowRect(_video.Hwnd, out var vr);   // device px on screen
        var dpi = VisualTreeHelper.GetDpi(this);
        _marquee.Left = (vr.Left + Math.Min(a.X, b.X)) / dpi.DpiScaleX;
        _marquee.Top = (vr.Top + Math.Min(a.Y, b.Y)) / dpi.DpiScaleY;
        _marquee.Width = Math.Max(2, Math.Abs(b.X - a.X)) / dpi.DpiScaleX;
        _marquee.Height = Math.Max(2, Math.Abs(b.Y - a.Y)) / dpi.DpiScaleY;
        if (!_marquee.IsVisible) _marquee.Show();
        _marquee.EnsureTopmost();
    }

    private void HideMarquee() => _marquee?.Hide();

    private void EndCrop(bool cancel)
    {
        _cropDragging = false;   // before ReleaseCapture — see WM_LBUTTONUP note
        _cropMode = false;
        ReleaseCapture();
        HideMarquee();
        if (cancel) _crop = _cropBeforeMode;
        UpdateVideoBounds();
        UpdateStatus();
    }

    private (double x, double y) FrozenToSource(System.Windows.Point p)
    {
        var nx = _destRectAtDragStart.Width > 0
            ? (p.X - _destRectAtDragStart.Left) / (double)_destRectAtDragStart.Width : 0;
        var ny = _destRectAtDragStart.Height > 0
            ? (p.Y - _destRectAtDragStart.Top) / (double)_destRectAtDragStart.Height : 0;
        return (_cropAtDragStart.Left + nx * _cropAtDragStart.Width,
                _cropAtDragStart.Top + ny * _cropAtDragStart.Height);
    }

    private static int Clamp(int v, int min, int max) => Math.Min(max, Math.Max(min, v));

    // ---------- toolbar / settings ----------

    private void OnPickWindow(object s, RoutedEventArgs e) => OpenPicker();

    internal void OpenPicker()
    {
        _settingsOpen = true;
        var dlg = new PickerWindow { Owner = this };
        var ok = dlg.ShowDialog();
        _settingsOpen = false;
        if (ok == true && dlg.Selected is { } info)
            SetMirrorSource(info);
    }

    private void OnSettings(object s, RoutedEventArgs e) => OpenSettings();

    internal void OpenSettings()
    {
        _settingsOpen = true;   // swallow hotkeys while binding
        var dlg = new SettingsWindow(this, _settings) { Owner = this };
        dlg.ShowDialog();
        _settingsOpen = false;
    }

    /// <summary>Re-reads persisted settings after the settings dialog changed them.</summary>
    internal void ApplySettings()
    {
        SetOverlayOpacity(_settings.Opacity);
        RebindHotkeys();
        ApplyLanguage();
    }

    private bool _compact;

    private void OnWindowSizeChanged(object s, SizeChangedEventArgs e)
    {
        var compact = ActualWidth < 400;
        if (compact == _compact) return;
        _compact = compact;
        ApplyButtonText();
    }

    /// <summary>Full labels normally, bare glyphs when the window is too
    /// narrow to fit the text (tooltips always keep the full name).</summary>
    private void ApplyButtonText()
    {
        BtnPick.Content = _compact ? "⧉" : Loc.PickWindow;
        BtnCrop.Content = _compact ? "✂" : Loc.Crop;
        BtnFit.Content = _compact ? "⛶" : Loc.Fit;
        BtnSettings.Content = _compact ? "⚙" : Loc.Settings;
        BtnPick.ToolTip = Loc.PickWindow;
        BtnCrop.ToolTip = Loc.Crop;
        BtnFit.ToolTip = Loc.Fit;
        BtnSettings.ToolTip = Loc.Settings;
    }

    internal void ApplyLanguage()
    {
        ApplyButtonText();
        EmptyHint.Text = Loc.EmptyHint(ToggleHotkeyName(), HideHotkeyName(), CinemaHotkeyName(), HoldHotkeyName());
        UpdateStatus();
        UpdateTrayMenu();
        if (_menuModeControl is not null)
        {
            _menuModeControl.Text = Loc.ModeControl;
            _menuModeHidden!.Text = Loc.ModeHidden;
            _menuModeGhost!.Text = Loc.ModeGhost;
            _menuSettings!.Text = Loc.Settings;
            _menuExit!.Text = Loc.TrayExit;
        }
    }

    private void UpdateStatus()
    {
        if (_mode == OverlayMode.Ghost) return;
        StatusText.Text = _thumb != IntPtr.Zero && _sourceHwnd != IntPtr.Zero
            ? Loc.StatusMirroring(_settings.LastSourceTitle, ToggleHotkeyName(), HideHotkeyName(), CinemaHotkeyName(), HoldHotkeyName())
                + (_sourceIconic ? "   ·   " + Loc.MinimizedNote
                   : _sourceProc.Equals("firefox", StringComparison.OrdinalIgnoreCase)
                       ? "   ·   " + Loc.BrowserFreezeNote : "")
            : Loc.StatusControl(ToggleHotkeyName(), HideHotkeyName(), CinemaHotkeyName(), HoldHotkeyName());
    }

    private void OnDragHandle(object s, MouseButtonEventArgs e)
    {
        // DragMove throws if the button is no longer pressed by the time the
        // call lands — the race is inherent in a drag handle, so guard it
        if (e.LeftButton != MouseButtonState.Pressed) return;
        try { DragMove(); } catch (InvalidOperationException) { }
    }

    private void OnHide(object s, RoutedEventArgs e) => ToggleVisibility();

    private void OnClose(object s, RoutedEventArgs e) => Close();

    // ---------- shutdown ----------

    private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _hotkeys.Dispose();
        if (_thumb != IntPtr.Zero) DwmUnregisterThumbnail(_thumb);
        _video.Destroy();

        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.Dispose();
            _tray = null;
        }

        if (WindowState != WindowState.Minimized)
        {
            _settings.Left = Left;
            _settings.Top = Top;
            _settings.Width = Width;
            _settings.Height = Height;
        }
        if (_thumb != IntPtr.Zero) SaveCropRect();
        _settings.Save();
    }
}
