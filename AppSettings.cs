using System.IO;
using System.Text.Json;

namespace OverPane;

public sealed class AppSettings
{
    public double Left { get; set; } = 100;
    public double Top { get; set; } = 100;
    public double Width { get; set; } = 560;
    public double Height { get; set; } = 360;
    public double Opacity { get; set; } = 1.0;
    public string LastSourceTitle { get; set; } = "";
    public string Language { get; set; } = "";
    public uint HotkeyKey { get; set; } = 0x91;      // VK_SCROLL
    public uint HotkeyModifiers { get; set; } = 0;   // MOD_* bits
    public uint HideKey { get; set; } = 0x4F;        // 'O'
    public uint HideModifiers { get; set; } = 0x3;   // Ctrl+Alt
    public uint CinemaKey { get; set; } = 0x63;      // VK_NUMPAD3
    public uint CinemaModifiers { get; set; } = 0;
    public bool Autostart { get; set; }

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
