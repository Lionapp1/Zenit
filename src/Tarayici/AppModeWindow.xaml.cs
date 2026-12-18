using System;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;

namespace Tarayici;

/// <summary>
/// Araç çubuğu olmadan tek bir siteyi gösteren pencere ("uygulama modu").
/// </summary>
public sealed partial class AppModeWindow : Window
{
    public AppModeWindow(string url)
    {
        InitializeComponent();

        AppWindow.Resize(new Windows.Graphics.SizeInt32(1000, 700));
        AppWindow.SetIcon("Assets/AppIcon.ico");

        InitializeAsync(url);
    }

    private async void InitializeAsync(string url)
    {
        try
        {
            await BrowserView.EnsureCoreWebView2Async();

            // Her yerde açık (light) tema uyumu
            BrowserView.DefaultBackgroundColor = Microsoft.UI.Colors.White;
            BrowserView.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Light;

            BrowserView.CoreWebView2.DocumentTitleChanged += (s, e) =>
                Title = BrowserView.CoreWebView2.DocumentTitle;
            BrowserView.Source = new Uri(url);
        }
        catch
        {
            // WebView başlatılamadı
        }
    }
}
