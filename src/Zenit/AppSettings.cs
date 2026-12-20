using System;
using System.IO;
using System.Text.Json;

namespace Zenit;

/// <summary>
/// Uygulama ayarları; %LOCALAPPDATA%\Zenit\settings.json içinde saklanır.
/// </summary>
public sealed class AppSettings
{
    private static AppSettings? _current;

    public static AppSettings Current => _current ??= Load();

    public string HomeUrl { get; set; } = "https://www.google.com";

    public bool CheckUpdatesOnStartup { get; set; } = true;

    /// <summary>Reklam ve izleyici alan adlarını engelle (gizlilik).</summary>
    public bool BlockTrackers { get; set; } = true;

    /// <summary>Sayfalarda JavaScript çalıştırma (gizlilik; bazı siteler bozulabilir).</summary>
    public bool BlockScripts { get; set; }

    /// <summary>Eklenti kimliği → açık/kapalı durumu.</summary>
    public System.Collections.Generic.Dictionary<string, bool> Extensions { get; set; } = new();

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "settings.json");

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath));
                if (loaded is not null)
                {
                    loaded.Normalize();
                    return loaded;
                }
            }
        }
        catch
        {
            // Bozuk ayar dosyası: varsayılanlara dön
        }

        return new AppSettings();
    }

    public static void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(FilePath, JsonSerializer.Serialize(Current));
        }
        catch
        {
            // Ayar yazılamadı
        }
    }

    private void Normalize()
    {
        if (string.IsNullOrWhiteSpace(HomeUrl))
        {
            HomeUrl = "https://www.google.com";
        }
    }
}
