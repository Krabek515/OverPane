using System.Globalization;

namespace OverPane;

/// <summary>UI strings, picked by the OS display language (Russian or English).</summary>
public static class Loc
{
    private static readonly bool Ru =
        CultureInfo.CurrentUICulture.TwoLetterISOLanguageName.Equals("ru", StringComparison.OrdinalIgnoreCase);

    public static string TabMirror => Ru ? "Зеркало" : "Mirror";
    public static string TabWeb => "Web";
    public static string TabMedia => Ru ? "Медиа" : "Media";
    public static string Pick => Ru ? "Выбрать" : "Pick";
    public static string Crop => Ru ? "Кадр" : "Crop";
    public static string Fit => Ru ? "Весь" : "Fit";
    public static string Go => Ru ? "Перейти" : "Go";

    public static string EmptyHint => Ru
        ? "OverPane\nНажми Scroll Lock, чтобы управлять мной."
        : "OverPane\nPress Scroll Lock to control me.";

    public static string StatusControl => Ru
        ? "Scroll Lock — обратно в призрак   ·   Ctrl+Alt+O — скрыть"
        : "Scroll Lock — back to ghost   ·   Ctrl+Alt+O — hide";

    public static string StatusMirroring(string title) => Ru
        ? $"Зеркало: {title}   ·   Scroll Lock — призрак"
        : $"Mirroring: {title}   ·   Scroll Lock — back to ghost";

    public static string PickFirst => Ru
        ? "Сначала выбери окно (Зеркало → Выбрать)."
        : "Pick a window first (Mirror → Pick).";

    public static string CropHint => Ru
        ? "Кадр: выдели область на картинке — Esc или правая кнопка отменяет."
        : "Crop: drag a rectangle on the image — Esc or right-click cancels.";

    public static string CannotMirror => Ru
        ? "Не удаётся отразить это окно."
        : "Cannot mirror this window.";

    public static string WebViewUnavailable => Ru
        ? "WebView2 недоступен — зеркало всё равно работает."
        : "WebView2 runtime unavailable — mirror mode still works.";

    public static string BadAddress => Ru ? "Неверный адрес." : "Bad address.";
    public static string NothingPlaying => Ru ? "Ничего не играет" : "Nothing is playing";

    public static string PickerTitle => Ru ? "OverPane — выбор окна" : "OverPane — pick a window";

    public static string PickerHint => Ru
        ? "Выбери окно для зеркала — или нажми «Выбрать кликом» и кликни по нужному окну (правая кнопка — отмена)."
        : "Choose a window to mirror — or press \"Pick by clicking\" and click the window itself (right-click cancels).";

    public static string Refresh => Ru ? "Обновить" : "Refresh";
    public static string PickByClick => Ru ? "Выбрать кликом" : "Pick by clicking";
    public static string CancelText => Ru ? "Отмена" : "Cancel";
}
