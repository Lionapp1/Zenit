using System;
using System.Collections.Generic;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;

namespace Zenit;

/// <summary>
/// Seçilen yabancı metni Türkçeye çevirir (anahtar gerektirmeyen Google Çeviri
/// web uç noktası; uzun metinler cümle sınırlarından parçalara bölünür).
/// </summary>
internal static class TranslationService
{
    private static readonly HttpClient Http = CreateClient();

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.TryAddWithoutValidation(
            "User-Agent",
            "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/126.0.0.0 Safari/537.36");
        client.DefaultRequestHeaders.TryAddWithoutValidation("Accept-Language", "tr-TR,tr;q=0.9,en;q=0.8");
        return client;
    }

    public static async Task<(string Text, string SourceLanguage)> TranslateToTurkishAsync(string text)
    {
        var source = (text ?? string.Empty).Trim();
        if (source.Length == 0)
        {
            return (string.Empty, string.Empty);
        }

        var chunks = SplitChunks(source, 1600);
        var sb = new StringBuilder();
        var language = string.Empty;

        foreach (var chunk in chunks)
        {
            var (translated, lang) = await TranslateChunkAsync(chunk);
            if (string.IsNullOrWhiteSpace(translated))
            {
                throw new InvalidOperationException("Çeviri boş döndü.");
            }

            if (sb.Length > 0 && sb[^1] != '\n' && translated[0] != '\n')
            {
                // Özgün parça satır sonuyla bittiyse satır sonunu koru, değilse tek boşlukla birleştir
                sb.Append(chunk.EndsWith("\n", StringComparison.Ordinal) ? '\n' : ' ');
            }

            sb.Append(translated);
            if (string.IsNullOrEmpty(language))
            {
                language = lang;
            }
        }

        return (sb.ToString().Trim(), language);
    }

    private static async Task<(string Text, string Source)> TranslateChunkAsync(string chunk)
    {
        // Ana uç nokta: dj=1 sade JSON döndürür: {"sentences":[{"trans":"..."}],"src":"en"}
        var primary = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=tr&dt=t&dj=1&q=" +
                      Uri.EscapeDataString(chunk);
        try
        {
            var json = await Http.GetStringAsync(primary);
            var result = Parse(json);
            if (!string.IsNullOrWhiteSpace(result.Text))
            {
                return result;
            }
        }
        catch
        {
            // Yedek uç noktayı dene
        }

        // Yedek 1: klasik dizi biçimi (dj olmadan)
        var fallback = "https://translate.googleapis.com/translate_a/single?client=gtx&sl=auto&tl=tr&dt=t&q=" +
                       Uri.EscapeDataString(chunk);
        try
        {
            var json2 = await Http.GetStringAsync(fallback);
            var parsed2 = Parse(json2);
            if (!string.IsNullOrWhiteSpace(parsed2.Text))
            {
                return parsed2;
            }
        }
        catch
        {
            // Son yedek uç noktayı dene
        }

        // Yedek 2: clients5 uç noktası
        var last = "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl=auto&tl=tr&q=" +
                   Uri.EscapeDataString(chunk);
        var json3 = await Http.GetStringAsync(last);
        var parsed3 = Parse(json3);
        if (!string.IsNullOrWhiteSpace(parsed3.Text))
        {
            return parsed3;
        }

        throw new InvalidOperationException("Çeviri alınamadı.");
    }

    private static (string Text, string Source) Parse(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var text = new StringBuilder();
        var source = string.Empty;

        if (root.ValueKind == JsonValueKind.Object)
        {
            // dj=1 biçimi: {"sentences":[{"trans":"..."}],"src":"en"}
            source = root.TryGetProperty("src", out var srcEl) && srcEl.ValueKind == JsonValueKind.String
                ? srcEl.GetString() ?? string.Empty
                : string.Empty;

            if (root.TryGetProperty("sentences", out var sentences) && sentences.ValueKind == JsonValueKind.Array)
            {
                foreach (var s in sentences.EnumerateArray())
                {
                    if (s.ValueKind == JsonValueKind.Object &&
                        s.TryGetProperty("trans", out var t) && t.ValueKind == JsonValueKind.String)
                    {
                        text.Append(t.GetString());
                    }
                }
            }

            return (text.ToString(), source);
        }

        if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0)
        {
            return (string.Empty, string.Empty);
        }

        var first = root[0];
        if (first.ValueKind != JsonValueKind.Array || first.GetArrayLength() == 0)
        {
            return (string.Empty, string.Empty);
        }

        var a0 = first[0];

        // clients5 biçimi: [["çeviri","en"]]
        if (a0.ValueKind == JsonValueKind.String)
        {
            text.Append(a0.GetString());
            if (first.GetArrayLength() > 1 && first[1].ValueKind == JsonValueKind.String)
            {
                source = first[1].GetString() ?? string.Empty;
            }

            return (text.ToString(), source);
        }

        // Klasik gtx biçimi: [[["çeviri","özgün",...],...],null,"en",...]
        if (a0.ValueKind == JsonValueKind.Array)
        {
            foreach (var seg in first.EnumerateArray())
            {
                if (seg.ValueKind == JsonValueKind.Array && seg.GetArrayLength() > 0 &&
                    seg[0].ValueKind == JsonValueKind.String)
                {
                    text.Append(seg[0].GetString());
                }
            }
        }

        if (root.GetArrayLength() > 2 && root[2].ValueKind == JsonValueKind.String)
        {
            source = root[2].GetString() ?? string.Empty;
        }
        else
        {
            for (var i = root.GetArrayLength() - 1; i >= 0 && string.IsNullOrEmpty(source); i--)
            {
                if (root[i].ValueKind == JsonValueKind.String)
                {
                    source = root[i].GetString() ?? string.Empty;
                }
            }
        }

        return (text.ToString(), source);
    }

    private static List<string> SplitChunks(string text, int maxLength)
    {
        var chunks = new List<string>();
        var index = 0;

        while (index < text.Length)
        {
            if (text.Length - index <= maxLength)
            {
                chunks.Add(text[index..]);
                break;
            }

            var window = text.Substring(index, maxLength);
            var cut = window.LastIndexOfAny(new[] { '\n', '.', '!', '?', ';', '。', '！', '？' });
            if (cut < maxLength / 3)
            {
                cut = window.LastIndexOf(' ');
            }
            if (cut < maxLength / 3)
            {
                cut = maxLength - 1;
            }

            chunks.Add(text.Substring(index, cut + 1));
            index += cut + 1;
        }

        return chunks;
    }

    public static string LanguageName(string? code)
    {
        var key = (code ?? string.Empty).Trim().ToLowerInvariant();
        var dash = key.IndexOf('-');
        if (dash > 0)
        {
            key = key[..dash];
        }

        return key switch
        {
            "en" => "İngilizce",
            "de" => "Almanca",
            "fr" => "Fransızca",
            "es" => "İspanyolca",
            "it" => "İtalyanca",
            "pt" => "Portekizce",
            "ru" => "Rusça",
            "ar" => "Arapça",
            "ja" => "Japonca",
            "ko" => "Korece",
            "zh" => "Çince",
            "nl" => "Hollandaca",
            "sv" => "İsveççe",
            "pl" => "Lehçe",
            "uk" => "Ukraynaca",
            "fa" => "Farsça",
            "el" => "Yunanca",
            "hi" => "Hintçe",
            "he" => "İbranice",
            "th" => "Tayca",
            "vi" => "Vietnamca",
            "id" => "Endonezce",
            "ro" => "Romence",
            "bg" => "Bulgarca",
            "cs" => "Çekçe",
            "da" => "Danca",
            "fi" => "Fince",
            "no" => "Norveççe",
            "hu" => "Macarca",
            "sr" => "Sırpça",
            "sk" => "Slovakça",
            "hr" => "Hırvatça",
            "az" => "Azerbaycanca",
            "tr" => "Türkçe",
            _ => "Yabancı dil",
        };
    }
}
