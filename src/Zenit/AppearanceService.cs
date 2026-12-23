using System;
using System.Collections.Generic;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace Zenit;

/// <summary>
/// Görünüm ayarlarını uygular: her zaman aydınlık (light) tema üzerinde
/// 4 ışık tonu ve 4 vurgu rengi. Renkler ortak fırçaların üzerinde
/// canlı değiştirildiği için açık tüm sayfalar anında güncellenir.
/// </summary>
internal static class AppearanceService
{
    // 4 aydınlık ton (sayfa zemini, kart, yüzey, ayraçlar)
    private static readonly Dictionary<string, (string Key, Color Page, Color Card, Color Surface, Color Divider, Color RowDivider)> Tones = new(StringComparer.OrdinalIgnoreCase)
    {
        ["clear"] = ("Berrak", Rgb(0xF6, 0xF7, 0xF9), Rgb(0xFF, 0xFF, 0xFF), Rgb(0xF7, 0xF8, 0xFA), Rgb(0xE8, 0xEA, 0xED), Rgb(0xF0, 0xF1, 0xF3)),
        ["ice"] = ("Buz", Rgb(0xF1, 0xF6, 0xFB), Rgb(0xFF, 0xFF, 0xFF), Rgb(0xEC, 0xF3, 0xFA), Rgb(0xDC, 0xE7, 0xF0), Rgb(0xE7, 0xEF, 0xF6)),
        ["sand"] = ("Kum", Rgb(0xFA, 0xF7, 0xF1), Rgb(0xFF, 0xFF, 0xFF), Rgb(0xF6, 0xF1, 0xE8), Rgb(0xE9, 0xE1, 0xD5), Rgb(0xF1, 0xEA, 0xDF)),
        ["sage"] = ("Adaçayı", Rgb(0xF1, 0xF8, 0xF4), Rgb(0xFF, 0xFF, 0xFF), Rgb(0xEB, 0xF5, 0xEF), Rgb(0xD6, 0xE7, 0xDC), Rgb(0xE4, 0xF0, 0xE8)),
    };

    // 4 vurgu rengi (ana renk + yumuşak zemin)
    private static readonly Dictionary<string, (string Key, Color Main, Color Soft)> Accents = new(StringComparer.OrdinalIgnoreCase)
    {
        ["blue"] = ("Mavi", Rgb(0x2B, 0x7F, 0xFF), Rgb(0xEE, 0xF4, 0xFF)),
        ["violet"] = ("Mor", Rgb(0x7C, 0x5C, 0xFF), Rgb(0xF1, 0xEE, 0xFF)),
        ["green"] = ("Yeşil", Rgb(0x16, 0xA3, 0x6A), Rgb(0xE8, 0xF7, 0xF0)),
        ["orange"] = ("Turuncu", Rgb(0xEA, 0x6C, 0x1B), Rgb(0xFF, 0xF1, 0xE6)),
    };

    private static Color Rgb(byte r, byte g, byte b) => Color.FromArgb(255, r, g, b);

    public static string NormalizeTone(string? value)
    {
        var key = (value ?? string.Empty).Trim().ToLowerInvariant();
        return Tones.ContainsKey(key) ? key : "clear";
    }

    public static string NormalizeAccent(string? value)
    {
        var key = (value ?? string.Empty).Trim().ToLowerInvariant();
        return Accents.ContainsKey(key) ? key : "blue";
    }

    /// <summary>Geçerli ayarlara göre tüm ortak renk fırçalarını günceller.</summary>
    public static void Apply() => Apply(AppSettings.Current);

    public static void Apply(AppSettings settings)
    {
        settings.ThemeTone = NormalizeTone(settings.ThemeTone);
        settings.AccentColor = NormalizeAccent(settings.AccentColor);

        var tone = Tones[settings.ThemeTone];
        var accent = Accents[settings.AccentColor];
        var res = Application.Current.Resources;

        SetBrush(res, "ZenitPageBackgroundBrush", tone.Page);
        SetBrush(res, "ZenitCardBrush", tone.Card);
        SetBrush(res, "ZenitSurfaceBrush", tone.Surface);
        SetBrush(res, "ZenitDividerBrush", tone.Divider);
        SetBrush(res, "ZenitRowDividerBrush", tone.RowDivider);
        SetBrush(res, "ZenitAddressBarBrush", tone.Card);
        SetBrush(res, "ZenitAccentBrush", accent.Main);
        SetBrush(res, "ZenitAccentSoftBrush", accent.Soft);
    }

    private static void SetBrush(ResourceDictionary resources, string key, Color color)
    {
        try
        {
            if (resources[key] is SolidColorBrush brush)
            {
                brush.Color = color;
            }
        }
        catch
        {
            // Kaynak bulunamadı; varsayılan renk kalır
        }
    }
}
