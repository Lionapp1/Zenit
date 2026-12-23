using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;

namespace Zenit;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private Window? _window;

    /// <summary>Ana tarayıcı penceresi (sekme başlığı senkronu için).</summary>
    public static Window? PrimaryWindow { get; private set; }

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        // Kaydedilmiş görünüm (ton + vurgu) pencere oluşmadan uygulanır
        AppearanceService.Apply();

        // WebView2 ortamını pencereyle paralel başlat: ilk sayfa daha hızlı açılır
        _ = WarmUpWebViewAsync();

        var appModeUrl = GetAppModeUrl();
        if (appModeUrl is not null)
        {
            // Masaüstü/Başlat menüsü kısayolundan açıldı: siteyi uygulama modunda göster
            _window = new AppModeWindow(appModeUrl);
            _window.Activate();
            return;
        }

        _window = new MainWindow();
        _window.Activate();
        PrimaryWindow = _window;
    }

    /// <summary>WebView2 ortamını önceden hazırlar; hata sekme açılışında ayrıca ele alınır.</summary>
    private static async Task WarmUpWebViewAsync()
    {
        try
        {
            await WebViewEnvironment.GetAsync();
        }
        catch
        {
            // Ortam başlatma hatası sekme açılışında ele alınır
        }
    }

    /// <summary>Komut satırında "--app=URL" varsa URL'yi döner.</summary>
    private static string? GetAppModeUrl()
    {
        foreach (var arg in Environment.GetCommandLineArgs())
        {
            if (arg.StartsWith("--app=", StringComparison.OrdinalIgnoreCase))
            {
                return arg["--app=".Length..];
            }
        }

        return null;
    }
}
