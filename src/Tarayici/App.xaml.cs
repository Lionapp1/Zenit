using System;
using Microsoft.UI.Xaml;

namespace Tarayici;

/// <summary>
/// Provides application-specific behavior to supplement the default Application class.
/// </summary>
public partial class App : Application
{
    private Window? _window;

    public App()
    {
        InitializeComponent();
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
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
