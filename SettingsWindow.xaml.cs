using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Microsoft.Win32;
using static OverPane.NativeMethods;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;

namespace OverPane;

public partial class SettingsWindow : Window
{
    private readonly MainWindow _owner;
    private readonly AppSettings _settings;
    private bool _ready;

    public SettingsWindow(MainWindow owner, AppSettings settings)
    {
        _owner = owner;
        _settings = settings;
        InitializeComponent();

        LangSys.Content = Loc.SystemDefault;
        (_settings.Language switch
        {
            "ru" => LangRu,
            "en" => LangEn,
            _ => LangSys,
        }).IsChecked = true;

        OpacitySlider.Value = _settings.Opacity;
        AutostartBox.IsChecked = _settings.Autostart;
        UpdateHotkeyDisplays();
        ApplyLanguage();
        _ready = true;
    }

    private void ApplyLanguage()
    {
        Title = Loc.Settings;
        LblLanguage.Text = Loc.LanguageLabel;
        LblOpacity.Text = Loc.OpacityLabel;
        LblHotkey.Text = Loc.HotkeyLabel;
        LblHideHotkey.Text = Loc.HideHotkeyLabel;
        LblHideUiHotkey.Text = Loc.HideUiHotkeyLabel;
        HotkeyHintText.Text = Loc.HotkeyHint;
        AutostartBox.Content = Loc.AutostartLabel;
        BtnClose.Content = Loc.Close;
        LangSys.Content = Loc.SystemDefault;
        UpdateOpacityDisplay();
    }

    private void OnLangChecked(object sender, RoutedEventArgs e)
    {
        if (!_ready || sender is not System.Windows.Controls.RadioButton rb) return;
        _settings.Language = rb.Tag as string ?? "";
        Loc.SetLanguage(_settings.Language);
        _owner.ApplySettings();
        ApplyLanguage();
    }

    private void OnOpacityChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        UpdateOpacityDisplay();
        if (!_ready) return;
        _settings.Opacity = OpacitySlider.Value;
        _owner.SetOverlayOpacity(OpacitySlider.Value);
    }

    private void UpdateOpacityDisplay() =>
        OpacityVal.Text = $"{(int)(OpacitySlider.Value * 100)}%";

    private void OnHotkeyKeyDown(object sender, KeyEventArgs e) => CaptureKey(e, which: 0);
    private void OnHideKeyDown(object sender, KeyEventArgs e) => CaptureKey(e, which: 1);
    private void OnHideUiKeyDown(object sender, KeyEventArgs e) => CaptureKey(e, which: 2);

    private void CaptureKey(KeyEventArgs e, int which)
    {
        var key = e.Key == Key.System ? e.SystemKey : e.Key;
        if (key is Key.LeftCtrl or Key.RightCtrl or Key.LeftAlt or Key.RightAlt
            or Key.LeftShift or Key.RightShift or Key.LWin or Key.RWin)
        {
            e.Handled = true;
            return;
        }

        uint mods = 0;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control)) mods |= MOD_CONTROL;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)) mods |= MOD_ALT;
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift)) mods |= 0x0004;   // MOD_SHIFT
        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Windows)) mods |= 0x0008; // MOD_WIN
        var vk = (uint)KeyInterop.VirtualKeyFromKey(key);

        if (which == 0) { _settings.HotkeyKey = vk; _settings.HotkeyModifiers = mods; }
        else if (which == 1) { _settings.HideKey = vk; _settings.HideModifiers = mods; }
        else { _settings.CinemaKey = vk; _settings.CinemaModifiers = mods; }

        _owner.ApplySettings();
        UpdateHotkeyDisplays();
        e.Handled = true;
    }

    private void OnHotkeyFocus(object sender, RoutedEventArgs e)
    {
        if (sender is System.Windows.Controls.TextBox box) box.Text = Loc.HotkeyHint;
    }

    private void OnHotkeyUnfocus(object sender, RoutedEventArgs e) => UpdateHotkeyDisplays();

    private void UpdateHotkeyDisplays()
    {
        HotkeyBox.Text = _owner.ToggleHotkeyName();
        HideBox.Text = _owner.HideHotkeyName();
        HideUiBox.Text = _owner.CinemaHotkeyName();
    }

    private void OnAutostartChanged(object sender, RoutedEventArgs e)
    {
        if (!_ready) return;
        var on = AutostartBox.IsChecked == true;
        _settings.Autostart = on;
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", true);
            if (on) key?.SetValue("OverPane", $"\"{Environment.ProcessPath}\"");
            else key?.DeleteValue("OverPane", false);
        }
        catch { }
    }

    private void OnClose(object sender, RoutedEventArgs e)
    {
        _settings.Save();
        _owner.ApplySettings();
        Close();
    }
}
