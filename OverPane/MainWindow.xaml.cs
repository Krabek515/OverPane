using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Threading;
using Microsoft.Web.WebView2.Core;
using static OverPane.NativeMethods;

namespace OverPane;

public partial class MainWindow : Window
{
    private const int HotkeyShowHide = 1;
    private const int HotkeyModeScrollLock = 2;
    private const int HotkeyModeAlt = 3;
    private const int ResizeBorder = 8;

    private enum Tab { Mirror, Web, Media }

    private readonly AppSettings _settings = AppSettings.Load();
    private readonly MediaService _media = new();
    private readonly DispatcherTimer _mediaTimer = new() { Interval = TimeSpan.FromSeconds(2) };

    private IntPtr _hwnd;
    private IntPtr _thumb;
    private IntPtr _sourceHwnd;
    private IntPtr _lastForeground;
    private bool _interactive;
    private bool _cropMode;
    private bool _cropDragging;
    private Tab _tab = Tab.Mirror;

    private RECT _sourceSize;
    private RECT _crop;
    private RECT _destRect;
    private RECT _cropBeforeMode;
    private RECT _cropAtDragStart;
    private RECT _destRectAtDragStart;
    private POINT _cropAnchor;

    public MainWindow()
    {
        InitializeComponent();
    }

    private void OnSourceInitialized(object sender, EventArgs e)
    {
        _hwnd = new WindowInteropHelper(this).Handle;
        HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);

        Left = _settings.Left;
        Top = _settings.Top;
        Width = _settings.Width;
        Height = _settings.Height;
        Opacity = _settings.Opacity;
        OpacitySlider.Value = _settings.Opacity;

        MirrorHost.MessageReceived += OnThumbMessage;
        _mediaTimer.Tick += async (_, _) => await RefreshNowPlaying();
        _mediaTimer.Start();

        SetGhost();
        RegisterHotKey(_hwnd, HotkeyShowHide, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)'O');
        RegisterHotKey(_hwnd, HotkeyModeScrollLock, 0, VK_SCROLL);
        RegisterHotKey(_hwnd, HotkeyModeAlt, MOD_CONTROL | MOD_ALT | MOD_NOREPEAT, (uint)'M');

        Loaded += OnLoaded;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            var env = await CoreWebView2Environment.CreateAsync(null, Path.Combine(AppSettings.DataDir, "WebView2"));
            await Browser.EnsureCoreWebView2Async(env);
            Browser.Source = new Uri(_settings.BrowserUrl);
            Browser.NavigationCompleted += (_, _) =>
            {
                _settings.BrowserUrl = Browser.Source?.ToString() ?? _settings.BrowserUrl;
                if (!_interactive) ApplyDescendantTransparency(true);
            };
        }
        catch
        {
            StatusText.Text = "WebView2 runtime unavailable — mirror mode still works.";
        }

        await _media.InitializeAsync();

        if (_settings.LastTab == "web") ShowTab(Tab.Web);
        else if (_settings.LastTab == "media") ShowTab(Tab.Media);
        else ShowTab(Tab.Mirror);

        TryReattachSource();
    }

    // ---------- mode switching ----------

    private void SetGhost()
    {
        _interactive = false;
        _cropMode = false;
        _cropDragging = false;
        ApplyClickThrough(true);
        Toolbar.Visibility = Visibility.Collapsed;
        WebBar.Visibility = Visibility.Collapsed;
        Chrome.BorderThickness = new Thickness(0);
        var fg = _lastForeground;
        _lastForeground = IntPtr.Zero;
        if (fg != IntPtr.Zero) SetForegroundWindow(fg);
    }

    private void SetInteractive()
    {
        _lastForeground = GetForegroundWindow();
        _interactive = true;
        ApplyClickThrough(false);
        Toolbar.Visibility = Visibility.Visible;
        WebBar.Visibility = _tab == Tab.Web ? Visibility.Visible : Visibility.Collapsed;
        Chrome.BorderThickness = new Thickness(1.5);
        Activate();
        if (_tab == Tab.Mirror && _thumb != IntPtr.Zero)
            SetFocus(MirrorHost.ChildHwnd);
        UpdateStatus();
    }

    private void ApplyClickThrough(bool ghost)
    {
        SetExStyleFlags(_hwnd, WS_EX_TRANSPARENT | WS_EX_NOACTIVATE, ghost);
        ApplyDescendantTransparency(ghost);
    }

    private void ApplyDescendantTransparency(bool ghost)
    {
        EnumChildWindows(_hwnd, (child, _) =>
        {
            SetExStyleFlags(child, WS_EX_TRANSPARENT, ghost);
            return true;
        }, IntPtr.Zero);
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
        if (msg == WM_HOTKEY)
        {
            switch (wParam.ToInt32())
            {
                case HotkeyShowHide:
                    if (IsVisible) Hide(); else { Show(); if (_interactive) Activate(); }
                    break;
                case HotkeyModeScrollLock:
                case HotkeyModeAlt:
                    if (_interactive) SetGhost(); else SetInteractive();
                    break;
            }
        }
        else if (msg == WM_NCHITTEST && _interactive)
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

        if (DwmRegisterThumbnail(MirrorHost.ChildHwnd, _sourceHwnd, out _thumb) != 0)
        {
            _sourceHwnd = IntPtr.Zero;
            StatusText.Text = "Cannot mirror this window.";
            return;
        }

        GetClientRect(_sourceHwnd, out _sourceSize);
        _crop = _sourceSize;
        _settings.LastSourceTitle = info.Title;
        MirrorHost.Visibility = Visibility.Visible;
        EmptyHint.Visibility = Visibility.Collapsed;
        UpdateThumbProps();
        UpdateStatus();
    }

    private void TryReattachSource()
    {
        if (string.IsNullOrWhiteSpace(_settings.LastSourceTitle)) return;
        var match = WindowCatalog.GetCapturableWindows()
            .FirstOrDefault(w => w.Title == _settings.LastSourceTitle);
        if (match is not null) SetMirrorSource(match);
    }

    private void UpdateThumbProps()
    {
        if (_thumb == IntPtr.Zero) return;
        GetClientRect(MirrorHost.ChildHwnd, out var host);
        if (host.Width <= 0 || host.Height <= 0 || _crop.Width <= 0 || _crop.Height <= 0) return;

        var scale = Math.Min(host.Width / (double)_crop.Width, host.Height / (double)_crop.Height);
        var dw = Math.Max(1, (int)(_crop.Width * scale));
        var dh = Math.Max(1, (int)(_crop.Height * scale));
        _destRect = new RECT
        {
            Left = (host.Width - dw) / 2,
            Top = (host.Height - dh) / 2,
            Right = (host.Width - dw) / 2 + dw,
            Bottom = (host.Height - dh) / 2 + dh,
        };

        var props = new DWM_THUMBNAIL_PROPERTIES
        {
            dwFlags = DWM_TNP_RECTDESTINATION | DWM_TNP_RECTSOURCE | DWM_TNP_OPACITY |
                      DWM_TNP_VISIBLE | DWM_TNP_SOURCECLIENTAREAONLY,
            rcDestination = _destRect,
            rcSource = _crop,
            opacity = 255,
            fVisible = true,
            fSourceClientAreaOnly = true,
        };
        DwmUpdateThumbnailProperties(_thumb, ref props);
    }

    private void OnMirrorSizeChanged(object sender, SizeChangedEventArgs e) => UpdateThumbProps();

    private void TryReattachThumbnail()
    {
        if (_thumb != IntPtr.Zero && _sourceHwnd != IntPtr.Zero && !IsWindow(_sourceHwnd))
        {
            _sourceHwnd = IntPtr.Zero;
            UpdateStatus();
        }
    }

    // ---------- input forwarding + crop ----------

    private void OnThumbMessage(ThumbnailHost.ChildMessage m)
    {
        if (!_interactive) return;
        if (_cropMode)
        {
            HandleCropMessage(m);
            return;
        }
        if (_thumb == IntPtr.Zero || _sourceHwnd == IntPtr.Zero) return;

        switch ((int)m.Msg)
        {
            case WM_LBUTTONDOWN:
            case WM_LBUTTONUP:
            case WM_RBUTTONDOWN:
            case WM_RBUTTONUP:
            case WM_MBUTTONDOWN:
            case WM_MBUTTONUP:
                ForwardButton((uint)m.Msg, m.LParam);
                break;
            case WM_MOUSEMOVE:
            {
                var (sx, sy) = ChildToSource(LoWord(m.LParam), HiWord(m.LParam));
                PostMessage(_sourceHwnd, WM_MOUSEMOVE, (IntPtr)ModifierFlags(0), MakeLParam(sx, sy));
                break;
            }
            case WM_MOUSEWHEEL:
                ForwardWheel(m.WParam, m.LParam);
                break;
            case WM_KEYDOWN:
            case WM_KEYUP:
                PostMessage(_sourceHwnd, m.Msg, m.WParam, m.LParam);
                break;
        }
    }

    private void ForwardButton(uint msg, IntPtr lParam)
    {
        var (sx, sy) = ChildToSource(LoWord(lParam), HiWord(lParam));
        PostMessage(_sourceHwnd, msg, (IntPtr)ModifierFlags(msg), MakeLParam(sx, sy));
    }

    private void ForwardWheel(IntPtr wParam, IntPtr lParam)
    {
        var pt = new POINT { X = LoWord(lParam), Y = HiWord(lParam) };
        ScreenToClient(MirrorHost.ChildHwnd, ref pt);
        var (sx, sy) = ChildToSource(pt.X, pt.Y);
        var sp = new POINT { X = sx, Y = sy };
        ClientToScreen(_sourceHwnd, ref sp);
        PostMessage(_sourceHwnd, WM_MOUSEWHEEL, wParam, MakeLParam(sp.X, sp.Y));
    }

    private (int x, int y) ChildToSource(int cx, int cy)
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
            StatusText.Text = "Pick a window first (Mirror → Pick).";
            return;
        }
        _cropMode = true;
        _cropBeforeMode = _crop;
        StatusText.Text = "Crop: drag a rectangle on the image — Esc or right-click cancels.";
    }

    private void OnResetCrop(object sender, RoutedEventArgs e)
    {
        if (_thumb == IntPtr.Zero) return;
        _crop = _sourceSize;
        _cropMode = false;
        _cropDragging = false;
        UpdateThumbProps();
        UpdateStatus();
    }

    private void HandleCropMessage(ThumbnailHost.ChildMessage m)
    {
        switch ((int)m.Msg)
        {
            case WM_LBUTTONDOWN:
                _cropDragging = true;
                _cropAnchor = new POINT { X = LoWord(m.LParam), Y = HiWord(m.LParam) };
                _cropAtDragStart = _crop;
                _destRectAtDragStart = _destRect;
                break;
            case WM_MOUSEMOVE when _cropDragging:
            {
                var cur = new POINT { X = LoWord(m.LParam), Y = HiWord(m.LParam) };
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
                    UpdateThumbProps();
                }
                break;
            }
            case WM_LBUTTONUP:
                _cropDragging = false;
                _cropMode = false;
                UpdateStatus();
                break;
            case WM_RBUTTONDOWN:
                EndCrop(cancel: true);
                break;
            case WM_KEYDOWN when (int)m.WParam == VK_ESCAPE:
                EndCrop(cancel: true);
                break;
        }
    }

    private void EndCrop(bool cancel)
    {
        if (cancel) _crop = _cropBeforeMode;
        _cropMode = false;
        _cropDragging = false;
        UpdateThumbProps();
        UpdateStatus();
    }

    private (double x, double y) FrozenToSource(POINT p)
    {
        var nx = _destRectAtDragStart.Width > 0
            ? (p.X - _destRectAtDragStart.Left) / (double)_destRectAtDragStart.Width : 0;
        var ny = _destRectAtDragStart.Height > 0
            ? (p.Y - _destRectAtDragStart.Top) / (double)_destRectAtDragStart.Height : 0;
        return (_cropAtDragStart.Left + nx * _cropAtDragStart.Width,
                _cropAtDragStart.Top + ny * _cropAtDragStart.Height);
    }

    private static int Clamp(int v, int min, int max) => Math.Min(max, Math.Max(min, v));

    // ---------- tabs / toolbar ----------

    private void ShowTab(Tab tab)
    {
        _tab = tab;
        var hasSource = _thumb != IntPtr.Zero;
        MirrorHost.Visibility = tab == Tab.Mirror && hasSource ? Visibility.Visible : Visibility.Collapsed;
        EmptyHint.Visibility = tab == Tab.Mirror && !hasSource ? Visibility.Visible : Visibility.Collapsed;
        Browser.Visibility = tab == Tab.Web ? Visibility.Visible : Visibility.Collapsed;
        MediaPanel.Visibility = tab == Tab.Media ? Visibility.Visible : Visibility.Collapsed;
        WebBar.Visibility = tab == Tab.Web && _interactive ? Visibility.Visible : Visibility.Collapsed;
        var mirrorControls = tab == Tab.Mirror ? Visibility.Visible : Visibility.Collapsed;
        BtnPick.Visibility = mirrorControls;
        BtnCrop.Visibility = mirrorControls;
        BtnResetCrop.Visibility = mirrorControls;
        _settings.LastTab = tab switch { Tab.Web => "web", Tab.Media => "media", _ => "mirror" };
        if (tab == Tab.Media) _ = RefreshNowPlaying();
        if (_interactive && tab == Tab.Mirror && hasSource) SetFocus(MirrorHost.ChildHwnd);
        UpdateStatus();
    }

    private void OnShowMirror(object s, RoutedEventArgs e)
    {
        ShowTab(Tab.Mirror);
        if (_thumb == IntPtr.Zero) OnPickWindow(s, e);
    }

    private void OnShowWeb(object s, RoutedEventArgs e) => ShowTab(Tab.Web);

    private void OnShowMedia(object s, RoutedEventArgs e) => ShowTab(Tab.Media);

    private void OnPickWindow(object s, RoutedEventArgs e)
    {
        var dlg = new PickerWindow { Owner = this };
        if (dlg.ShowDialog() == true && dlg.Selected is { } info)
            SetMirrorSource(info);
    }

    private void UpdateStatus()
    {
        if (!_interactive) return;
        StatusText.Text = _thumb != IntPtr.Zero && _sourceHwnd != IntPtr.Zero
            ? $"Mirroring: {_settings.LastSourceTitle}   ·   Scroll Lock — back to ghost"
            : "Scroll Lock — back to ghost   ·   Ctrl+Alt+O — hide";
    }

    private void OnDragHandle(object s, MouseButtonEventArgs e) => DragMove();

    private void OnOpacityChanged(object s, RoutedPropertyChangedEventArgs<double> e)
    {
        Opacity = OpacitySlider.Value;
        _settings.Opacity = OpacitySlider.Value;
    }

    private void OnHide(object s, RoutedEventArgs e) => Hide();

    private void OnClose(object s, RoutedEventArgs e) => Close();

    // ---------- browser ----------

    private void OnAddressKeyDown(object s, KeyEventArgs e)
    {
        if (e.Key == Key.Enter) Navigate();
    }

    private void OnGo(object s, RoutedEventArgs e) => Navigate();

    private void Navigate()
    {
        var url = AddressBox.Text.Trim();
        if (url.Length == 0) return;
        if (!url.Contains("://")) url = "https://" + url;
        try { Browser.Source = new Uri(url); } catch { StatusText.Text = "Bad address."; }
    }

    // ---------- media ----------

    private async Task RefreshNowPlaying()
    {
        if (_tab != Tab.Media || !IsVisible) return;
        NowPlaying.Text = await _media.GetNowPlayingAsync();
    }

    private async void OnMediaToggle(object s, RoutedEventArgs e) { await _media.TogglePlayAsync(); await RefreshNowPlaying(); }
    private async void OnMediaNext(object s, RoutedEventArgs e) { await _media.NextAsync(); await RefreshNowPlaying(); }
    private async void OnMediaPrev(object s, RoutedEventArgs e) { await _media.PrevAsync(); await RefreshNowPlaying(); }

    // ---------- shutdown ----------

    private void OnWindowClosing(object sender, System.ComponentModel.CancelEventArgs e)
    {
        _mediaTimer.Stop();
        for (var id = HotkeyShowHide; id <= HotkeyModeAlt; id++)
            UnregisterHotKey(_hwnd, id);
        if (_thumb != IntPtr.Zero) DwmUnregisterThumbnail(_thumb);

        if (WindowState != WindowState.Minimized)
        {
            _settings.Left = Left;
            _settings.Top = Top;
            _settings.Width = Width;
            _settings.Height = Height;
        }
        _settings.Opacity = Opacity;
        _settings.Save();
    }
}
