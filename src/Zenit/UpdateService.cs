using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Zenit;

public sealed record UpdateInfo(
    Version Version,
    string Tag,
    string DownloadUrl,
    string ReleaseNotes,
    string? Sha256);

/// <summary>
/// GitHub Releases tabanlı güncelleme: yeni sürümü kontrol eder, kurulum
/// paketini indirir (ilerleme + SHA-256 doğrulama) ve sessizce çalıştırır.
/// </summary>
public static class UpdateService
{
    private const string LatestReleaseApi = "https://api.github.com/repos/Lionapp1/Zenit/releases/latest";

    public static Version CurrentVersion =>
        typeof(UpdateService).Assembly.GetName().Version ?? new Version(1, 0, 0);

    private static HttpClient CreateHttpClient()
    {
        var http = new HttpClient();
        http.DefaultRequestHeaders.UserAgent.ParseAdd("Zenit-Updater");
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

        var notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? string.Empty : string.Empty;

        string? downloadUrl = null;
        string? sha256 = null;
        if (root.TryGetProperty("assets", out var assets))
        {
            foreach (var asset in assets.EnumerateArray())
            {
                var name = asset.TryGetProperty("name", out var n) ? n.GetString() ?? string.Empty : string.Empty;
                if (!name.EndsWith("Setup.exe", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                if (asset.TryGetProperty("browser_download_url", out var url))
                {
                    downloadUrl = url.GetString();
                }

                // GitHub asset digest: "sha256:<hex>" (varsa doğrulama için)
                if (asset.TryGetProperty("digest", out var digest))
                {
                    var text = digest.GetString();
                    if (!string.IsNullOrEmpty(text) && text.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    {
                        sha256 = text["sha256:".Length..];
                    }
                }

                break;
            }
        }

        return downloadUrl is null ? null : new UpdateInfo(version, tag, downloadUrl, notes, sha256);
    }

    /// <summary>
    /// Kurulum paketini geçici klasöre indirir; ilerlemeyi bildirir ve
    /// varsa SHA-256 özetini doğrular (bozuk/eksik indirmeyi engeller).
    /// </summary>
    public static async Task<string> DownloadAsync(
        UpdateInfo info,
        IProgress<double>? progress = null,
        CancellationToken cancellationToken = default)
    {
        using var http = CreateHttpClient();
        using var response = await http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        response.EnsureSuccessStatusCode();

        var total = response.Content.Headers.ContentLength ?? -1;
        var path = Path.Combine(Path.GetTempPath(), $"Zenit-Setup-{info.Tag}.exe");

        await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
        await using (var output = File.Create(path))
        {
            var buffer = new byte[81920];
            long received = 0;
            int read;
            while ((read = await input.ReadAsync(buffer, cancellationToken)) > 0)
            {
                await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                received += read;
                if (total > 0)
                {
                    progress?.Report((double)received / total);
                }
            }
        }

        if (!string.IsNullOrEmpty(info.Sha256))
        {
            await using var verify = File.OpenRead(path);
            var hash = Convert.ToHexString(await SHA256.HashDataAsync(verify, cancellationToken));
            if (!hash.Equals(info.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                File.Delete(path);
                throw new InvalidOperationException("Güncelleme dosyası doğrulanamadı (SHA-256 uyuşmuyor).");
            }
        }

        progress?.Report(1);
        return path;
    }

    /// <summary>
    /// Kurulumu sessizce çalıştırır; kurulum ne olursa olsun uygulamayı
    /// yeniden açar (kullanıcı boşta kalmaz) ve geçici dosyaları temizler.
    /// </summary>
    public static void InstallAndRestart(string setupPath)
    {
        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
        var logPath = Path.Combine(Path.GetTempPath(), "Zenit-Update.log");

        var script =
            "@echo off\r\n" +
            "setlocal\r\n" +
            "rem Zenit guncelleme betigi\r\n" +
            "start \"\" /wait \"" + setupPath + "\" /SILENT /CLOSEAPPLICATIONS /NORESTART\r\n" +
            "if errorlevel 1 echo Kurulum hata kodu: %errorlevel% >> \"" + logPath + "\"\r\n" +
            (exePath.Length > 0 ? "start \"\" \"" + exePath + "\"\r\n" : string.Empty) +
            "del \"" + setupPath + "\" >nul 2>&1\r\n";

        var scriptPath = Path.Combine(Path.GetTempPath(), "Zenit-Update.cmd");
        File.WriteAllText(scriptPath, script);

        Process.Start(new ProcessStartInfo
        {
            FileName = "cmd.exe",
            Arguments = "/c \"" + scriptPath + "\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        });
    }
}
