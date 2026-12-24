using System;
using Microsoft.UI.Xaml;
using Microsoft.Web.WebView2.Core;

namespace Zenit;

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

        // Uygulama penceresi ekrani kaplayacak sekilde buyutulur
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.Maximize();
        }

        InitializeAsync(url);
    }

    private async void InitializeAsync(string url)
    {
        try
        {
            await BrowserView.EnsureCoreWebView2Async(await WebViewEnvironment.GetAsync());

            // Her yerde açık (light) tema uyumu
            BrowserView.DefaultBackgroundColor = Microsoft.UI.Colors.White;
            BrowserView.CoreWebView2.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Light;

            // Edge kimliğini gizle (siteler Chrome gibi davransın)
            var userAgent = BrowserView.CoreWebView2.Settings.UserAgent;
            var edgeIndex = userAgent.IndexOf(" Edg/", StringComparison.Ordinal);
            if (edgeIndex > 0)
            {
                BrowserView.CoreWebView2.Settings.UserAgent = userAgent[..edgeIndex];
            }

            var extensionBundle = new System.Text.StringBuilder();
            var privacy = PrivacyService.BuildPrivacyScript();
            if (!string.IsNullOrEmpty(privacy))
            {
                extensionBundle.Append(privacy).Append("\n;\n");
            }
            extensionBundle.Append(ExtensionService.RuntimeScript);
            foreach (var extensionScript in ExtensionService.GetEnabledScripts())
            {
                extensionBundle.Append("\n;\n").Append(extensionScript);
            }
            _ = BrowserView.CoreWebView2.AddScriptToExecuteOnDocumentCreatedAsync(extensionBundle.ToString());

            PrivacyService.Apply(BrowserView.CoreWebView2);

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
