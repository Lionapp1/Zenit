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

    /// <summary>İzleme koruması düzeyi: off, basic, balanced, strict.</summary>
    public string TrackingProtection { get; set; } = "balanced";

    /// <summary>Sayfalarda JavaScript çalıştırma (gizlilik; bazı siteler bozulabilir).</summary>
    public bool BlockScripts { get; set; }

    /// <summary>Üçüncü taraf çerezleri engelle (gelişmiş gizlilik).</summary>
    public bool BlockThirdPartyCookies { get; set; } = true;

    /// <summary>Sitelere "Do Not Track" sinyali gönder.</summary>
    public bool SendDoNotTrack { get; set; } = true;

    /// <summary>Yalnızca HTTPS: mümkünse HTTP adreslerini HTTPS'e yükselt.</summary>
    public bool HttpsOnlyMode { get; set; }

    /// <summary>Kullanıcı istemi olmayan açılır pencereleri engelle.</summary>
    public bool BlockPopups { get; set; } = true;

    /// <summary>URL'lerdeki izleme parametrelerini (utm, fbclid, gclid...) temizle.</summary>
    public bool CleanTrackingUrls { get; set; } = true;

    /// <summary>Başlangıçta atlanan güncelleme etiketi (kullanıcı "Bu sürümü atla" seçerse).</summary>
    public string SkippedUpdateVersion { get; set; } = string.Empty;

    /// <summary>Taraftar panelinde açık olan URL.</summary>
    public string FanPanelUrl { get; set; } = "https://www.sofascore.com/tr/";

    /// <summary>Taraftar paneli açık mı.</summary>
    public bool FanPanelOpen { get; set; }

    /// <summary>Seçili takım adı (taraftar paneli).</summary>
    public string FanTeam { get; set; } = "Galatasaray";

    /// <summary>Yerel parola yöneticisi: oturum açma bilgilerini kaydetmeyi öner.</summary>
    public bool SavePasswords { get; set; } = true;

    /// <summary>Kaydedilmiş parolaları ve form verilerini otomatik doldur.</summary>
    public bool AutofillEnabled { get; set; } = true;

    /// <summary>Eklenti kimliği → açık/kapalı durumu.</summary>
    public System.Collections.Generic.Dictionary<string, bool> Extensions { get; set; } = new();

    // ----- Görünüm (her zaman aydınlık) -----

    /// <summary>Aydınlık ton: clear, ice, sand, sage.</summary>
    public string ThemeTone { get; set; } = "clear";

    /// <summary>Vurgu rengi: blue, violet, green, orange.</summary>
    public string AccentColor { get; set; } = "blue";

    /// <summary>Üst barda buzlu cam (akrilik) efekti.</summary>
    public bool UseGlass { get; set; } = true;

    /// <summary>Daha sıkı araç çubuğu / sekme yerleşimi.</summary>
    public bool CompactLayout { get; set; }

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
            Storage.WriteAtomic(FilePath, JsonSerializer.Serialize(Current));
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

        ThemeTone = AppearanceService.NormalizeTone(ThemeTone);
        AccentColor = AppearanceService.NormalizeAccent(AccentColor);
        TrackingProtection = NormalizeTrackingProtection(TrackingProtection);
    }

    public static string NormalizeTrackingProtection(string? value)
        => value?.Trim().ToLowerInvariant() switch
        {
            "off" => "off",
            "basic" => "basic",
            "strict" => "strict",
            _ => "balanced",
        };
}
