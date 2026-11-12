using System.Globalization;

namespace OverPane;

/// <summary>UI strings, picked by the OS display language (Russian or English).</summary>
public static class Loc
{
    private static bool _ru = Detect();

    private static bool Detect() =>
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);

    /// <summary>code: "ru", "en" or "" (system default).</summary>
    public static void SetLanguage(string code) => _ru = code switch
    {
        "ru" => true,
        "en" => false,
        _ => Detect(),
    };

    public static string PickWindow => Ru ? "Выбрать окно" : "Pick window";
    public static string Crop => Ru ? "Обрезать" : "Crop area";
    public static string Fit => Ru ? "Всё окно" : "Full window";
    public static string Settings => Ru ? "Настройки" : "Settings";

    public static string EmptyHint(string toggle, string hide) => Ru
        ? $"OverPane\n{toggle} — режим управления   ·   {hide} — скрыть"
        : $"OverPane\n{toggle} — control mode   ·   {hide} — hide";

    public static string StatusControl(string toggle, string hide) => Ru
        ? $"{toggle} — обратно в призрак   ·   {hide} — скрыть"
        : $"{toggle} — back to ghost   ·   {hide} — hide";

    public static string StatusMirroring(string title, string hotkey) => Ru
        ? $"Зеркало: {title}   ·   {hotkey} — призрак"
        : $"Mirroring: {title}   ·   {hotkey} — back to ghost";

    public static string PickFirst => Ru
        ? "Сначала выбери окно — кнопка «Выбрать окно»."
        : "Pick a window first — the \"Pick window\" button.";

    public static string CropHint => Ru
        ? "Кадр: выдели область на картинке — Esc или правая кнопка отменяет."
        : "Crop: drag a rectangle on the image — Esc or right-click cancels.";

    public static string CannotMirror => Ru
        ? "Не удаётся отразить это окно."
        : "Cannot mirror this window.";

    // settings
    public static string LanguageLabel => Ru ? "Язык" : "Language";
    public static string SystemDefault => Ru ? "Как в системе" : "System default";
    public static string OpacityLabel => Ru ? "Прозрачность" : "Opacity";
    public static string AutostartLabel => Ru ? "Запускать с Windows" : "Launch with Windows";
    public static string HotkeyLabel => Ru ? "Клавиша режима управления" : "Control mode hotkey";
    public static string HideHotkeyLabel => Ru ? "Клавиша скрыть/показать" : "Show/hide hotkey";
    public static string HotkeyHint => Ru ? "кликни и нажми комбинацию" : "click and press a key combo";
    public static string Close => Ru ? "Закрыть" : "Close";

    // tray
    public static string TrayShow => Ru ? "Показать" : "Show";
    public static string TrayHide => Ru ? "Скрыть" : "Hide";
    public static string TrayControl => Ru ? "Режим управления" : "Control mode";
    public static string TrayExit => Ru ? "Выход" : "Exit";

    // picker
    public static string PickerTitle => Ru ? "OverPane — выбор окна" : "OverPane — pick a window";
    public static string PickerHint => Ru
        ? "Выбери окно для зеркала — или нажми «Выбрать кликом» и кликни по нужному окну (правая кнопка — отмена)."
        : "Choose a window to mirror — or press \"Pick by clicking\" and click the window itself (right-click cancels).";
    public static string Refresh => Ru ? "Обновить" : "Refresh";
    public static string PickByClick => Ru ? "Выбрать кликом" : "Pick by clicking";
    public static string CancelText => Ru ? "Отмена" : "Cancel";

    private static bool Ru => _ru;
}
