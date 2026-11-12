using System.IO;
using System.Text.Json;

namespace OverPane;

public sealed class AppSettings
{
    public double Left { get; set; } = 100;
    public double Top { get; set; } = 100;
    public double Width { get; set; } = 560;
    public double Height { get; set; } = 360;
    public double Opacity { get; set; } = 0.95;
    public string BrowserUrl { get; set; } = "https://www.youtube.com";
    public string LastTab { get; set; } = "mirror";
    public string LastSourceTitle { get; set; } = "";

    public static string DataDir =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "OverPane");

    private static string FilePath => Path.Combine(DataDir, "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
                return JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath)) ?? new();
        }
        catch { }
        return new();
    }

    public void Save()
    {
        try
        {
            Directory.CreateDirectory(DataDir);
            File.WriteAllText(FilePath, JsonSerializer.Serialize(this));
        }
        catch { }
    }
}
