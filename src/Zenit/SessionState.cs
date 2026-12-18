using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Zenit;

/// <summary>
/// Açık sekmeleri oturumlar arasında saklar (yeniden başlatma ve güncelleme
/// sonrası sekmeler geri gelir). Girişler/çerezler WebView2 profilinde kalır.
/// </summary>
public sealed class SessionState
{
    public List<string> Urls { get; set; } = new();

    public int ActiveIndex { get; set; }

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "session.json");

    public static SessionState Load()
    {
        try
        {
            if (File.Exists(FilePath))
            {
                return JsonSerializer.Deserialize<SessionState>(File.ReadAllText(FilePath)) ?? new SessionState();
            }
        }
        catch
        {
            // Bozuk oturum dosyası: yok say
        }

        return new SessionState();
    }

    public static void Save(List<string> urls, int activeIndex)
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            var state = new SessionState { Urls = urls, ActiveIndex = activeIndex };
            File.WriteAllText(FilePath, JsonSerializer.Serialize(state));
        }
        catch
        {
            // Oturum yazılamadı
        }
    }
}
