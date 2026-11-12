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

    public static string EmptyHint(string toggle, string hide, string hidden) => Ru
        ? $"OverPane\n{toggle} — призрак   ·   {hidden} — без панели   ·   {hide} — скрыть"
        : $"OverPane\n{toggle} — ghost   ·   {hidden} — no UI   ·   {hide} — hide";

    public static string StatusControl(string toggle, string hide, string hidden) => Ru
        ? $"{toggle} — призрак   ·   {hidden} — без панели   ·   {hide} — скрыть"
        : $"{toggle} — ghost   ·   {hidden} — no UI   ·   {hide} — hide";

    public static string StatusMirroring(string title, string hotkey, string hide, string hidden) => Ru
        ? $"Зеркало: {title}   ·   {hotkey} — призрак   ·   {hidden} — без панели   ·   {hide} — скрыть"
        : $"Mirroring: {title}   ·   {hotkey} — ghost   ·   {hidden} — no UI   ·   {hide} — hide";

    public static string PickFirst => Ru
        ? "Сначала выбери окно — кнопка «Выбрать окно»."
        : "Pick a window first — the \"Pick window\" button.";

    public static string CropHint => Ru
        ? "Кадр: выдели область на картинке — Esc или правая кнопка отменяет."
        : "Crop: drag a rectangle on the image — Esc or right-click cancels.";

    public static string CannotMirror => Ru
        ? "Не удаётся отразить это окно."
        : "Cannot mirror this window.";

    public static string BrowserHintTitle => Ru
        ? "Браузер может замирать"
        : "Browser may freeze";

    public static string BrowserHintText => Ru
        ? "Если видео встаёт, когда окно браузера полностью закрыто другим окном — перезапусти браузер с флагом --disable-backgrounding-occluded-windows"
        : "If the video freezes while the browser window is fully covered, relaunch the browser with --disable-backgrounding-occluded-windows";

    public static string RelaunchTitle => Ru
        ? "Перезапустить браузер?"
        : "Restart browser?";

    public static string RelaunchText => Ru
        ? "Браузер встаёт на паузу, когда его окно полностью закрыто другим окном — видео в зеркале будет замерзать.\n\nПерезапустить его сейчас с нужным параметром? Все вкладки восстановятся автоматически."
        : "Browsers pause rendering while fully covered by another window, so the mirrored video will freeze.\n\nRestart it now with the needed flag? All tabs will be restored automatically.";

    public static string RestartingBrowser => Ru
        ? "Перезапускаю браузер…"
        : "Restarting browser…";

    // settings
    public static string LanguageLabel => Ru ? "Язык" : "Language";
    public static string SystemDefault => Ru ? "Как в системе" : "System default";
    public static string OpacityLabel => Ru ? "Прозрачность" : "Opacity";
    public static string AutostartLabel => Ru ? "Запускать с Windows" : "Launch with Windows";
    public static string HotkeyLabel => Ru ? "Клавиша режима управления" : "Control mode hotkey";
    public static string HideHotkeyLabel => Ru ? "Клавиша скрыть/показать" : "Show/hide hotkey";
    public static string HideUiHotkeyLabel => Ru ? "Клавиша «без панели»" : "No-UI mode hotkey";
    public static string HotkeyHint => Ru ? "кликни и нажми комбинацию" : "click and press a key combo";
    public static string Close => Ru ? "Закрыть" : "Close";

    // tray
    public static string TrayShow => Ru ? "Показать" : "Show";
    public static string TrayHide => Ru ? "Скрыть" : "Hide";
    public static string TrayControl => Ru ? "Режим управления" : "Control mode";
    public static string ModeControl => Ru ? "Управление" : "Control";
    public static string ModeHidden => Ru ? "Без панели" : "No UI";
    public static string ModeGhost => Ru ? "Призрак" : "Ghost";

    public static string SourceMinimized(string title) => Ru
        ? $"Зеркало: {title}   ·   источник свёрнут — кадр заморожен"
        : $"Mirroring: {title}   ·   source minimized — frame frozen";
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
