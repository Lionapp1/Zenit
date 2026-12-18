using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Tarayici;

public sealed record UpdateInfo(Version Version, string Tag, string DownloadUrl);

/// <summary>
/// GitHub Releases tabanlı güncelleme: yeni sürümü kontrol eder, kurulum
/// paketini indirir ve sessizce çalıştırır (Chrome'daki güncelleme akışı gibi).
/// </summary>
public static class UpdateService
{
    private const string LatestReleaseApi = "https://api.github.com/repos/Lionapp1/Tarayici/releases/latest";

    public static Version CurrentVersion =>
        typeof(UpdateService).Assembly.GetName().Version ?? new Version(1, 0, 0);

    private static HttpClient CreateHttpClient()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Tarayici-Updater");
        return http;
    }

    /// <summary>Yeni bir sürüm varsa bilgisini döner; yoksa null.</summary>
    public static async Task<UpdateInfo?> CheckAsync()
    {
        using var http = CreateHttpClient();
        using var response = await http.GetAsync(LatestReleaseApi);
        if (!response.IsSuccessStatusCode)
        {
            return null;
        }

        using var stream = await response.Content.ReadAsStreamAsync();
        using var doc = await JsonDocument.ParseAsync(stream);
        var root = doc.RootElement;

        if (!root.TryGetProperty("tag_name", out var tagElement))
        {
            return null;
        }

        var tag = tagElement.GetString() ?? string.Empty;
        if (!Version.TryParse(tag.TrimStart('v', 'V'), out var version) || version <= CurrentVersion)
        {
            return null;
        }

        string? downloadUrl = null;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                if (name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase) &&
                    asset.TryGetProperty("browser_download_url", out var url))
                {
                    downloadUrl = url.GetString();
                    break;
                }
            }
        }

        return downloadUrl is null ? null : new UpdateInfo(version, tag, downloadUrl);
    }

    /// <summary>Kurulum paketini geçici klasöre indirir ve yolunu döner.</summary>
    public static async Task<string> DownloadAsync(UpdateInfo info)
    {
        using var http = CreateHttpClient();
        var bytes = await http.GetByteArrayAsync(info.DownloadUrl);
        var path = Path.Combine(Path.GetTempPath(), $"Tarayici-Setup-{info.Tag}.exe");
        await File.WriteAllBytesAsync(path, bytes);
        return path;
    }

    /// <summary>Kurulumu sessizce başlatır (Inno Setup).</summary>
    public static void RunInstaller(string setupPath)
    {
        Process.Start(new ProcessStartInfo(setupPath, "/SILENT /NOCANCEL")
        {
            UseShellExecute = true,
        });
    }
}
