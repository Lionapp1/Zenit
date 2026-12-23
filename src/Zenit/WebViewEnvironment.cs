using System;
using System.IO;
using System.Threading.Tasks;
using Microsoft.Web.WebView2.Core;

namespace Zenit;

/// <summary>
/// Tüm pencereler ve sekmeler için tek WebView2 ortamı: tek tarayıcı süreci,
/// tek kullanıcı verisi klasörü → daha hızlı açılış ve sekme oluşturma.
/// </summary>
internal static class WebViewEnvironment
{
    private static Task<CoreWebView2Environment>? _environmentTask;

    public static Task<CoreWebView2Environment> GetAsync() => _environmentTask ??= CreateAsync();

    /// <summary>WebView2 kullanıcı veri klasörü (tarayıcı profili).</summary>
    public static string UserDataFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "WebView2");

    private static async Task<CoreWebView2Environment> CreateAsync()
    {
        var userDataFolder = UserDataFolder;
        Directory.CreateDirectory(userDataFolder);

        var options = new CoreWebView2EnvironmentOptions
        {
            // Disk önbelleğini sınırla (Chromium anahtarı): profil klasörü şişmesin
            AdditionalBrowserArguments = "--disk-cache-size=268435456",
            // Chrome (WebView2) eklentilerini etkinleştir: profil üzerinden yüklenip yönetilir
            AreBrowserExtensionsEnabled = true,
        };

        return await CoreWebView2Environment.CreateWithOptionsAsync(null, userDataFolder, options);
    }
}
