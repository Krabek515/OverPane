namespace OverPane;

public partial class App : System.Windows.Application
{
    protected override void OnStartup(System.Windows.StartupEventArgs e)
    {
        // software-rendering escape hatch for broken GPU drivers / capture rigs
        if (System.Environment.GetEnvironmentVariable("OVERPANE_SW_RENDER") == "1")
            System.Windows.Media.RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.SoftwareOnly;
        System.Windows.Forms.Application.SetHighDpiMode(System.Windows.Forms.HighDpiMode.PerMonitorV2);
        DispatcherUnhandledException += (_, args) =>
        {
            CrashLog.Write("Dispatcher", args.Exception);
            args.Handled = true;
        };
        System.AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            CrashLog.Write("Domain", args.ExceptionObject as System.Exception);
        System.Threading.Tasks.TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            CrashLog.Write("Task", args.Exception);
            args.SetObserved();
        };
        base.OnStartup(e);
    }
}

internal static class CrashLog
{
    private static readonly object _lock = new();

    public static void Write(string kind, System.Exception? ex)
    {
        lock (_lock)
        {
            try
            {
                System.IO.Directory.CreateDirectory(AppSettings.DataDir);
                System.IO.File.AppendAllText(
                    System.IO.Path.Combine(AppSettings.DataDir, "crash.log"),
                    $"[{System.DateTime.Now:HH:mm:ss}] {kind}: {ex}\n\n");
            }
            catch { }
        }
    }
}
