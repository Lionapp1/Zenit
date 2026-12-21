using System;
using Microsoft.Web.WebView2.Core;

namespace Zenit;

/// <summary>
/// Gizlilik: bilinen reklam/izleyici alan adlarına giden istekleri engeller ve
/// JavaScript ayarını uygular. Tüm WebView2 örneklerinde (sekme ve uygulama modu) ortaktır.
/// </summary>
public static class PrivacyService
{
    private static readonly string[] TrackerDomains =
    {
        "doubleclick.net",
        "googlesyndication.com",
        "googleadservices.com",
        "adservice.google.com",
        "google-analytics.com",
        "googletagmanager.com",
        "amazon-adsystem.com",
        "connect.facebook.net",
        "scorecardresearch.com",
        "criteo.com",
        "criteo.net",
        "taboola.com",
        "outbrain.com",
        "adnxs.com",
        "rubiconproject.com",
        "pubmatic.com",
        "openx.net",
        "quantserve.com",
        "hotjar.com",
        "mixpanel.com",
        "segment.io",
        "amplitude.com",
        "appsflyer.com",
        "adjust.com",
        "moatads.com",
        "casalemedia.com",
        "smartadserver.com",
        "sharethrough.com",
        "teads.tv",
        "clarity.ms",
    };

    /// <summary>İzleyici filtrelerini ve betik ayarını bu WebView'e uygular.</summary>
    public static void Apply(CoreWebView2 core)
    {
        try
        {
            foreach (var domain in TrackerDomains)
            {
                core.AddWebResourceRequestedFilter(
                    "https://" + domain + "/*",
                    CoreWebView2WebResourceContext.All,
                    CoreWebView2WebResourceRequestSourceKinds.All);
                core.AddWebResourceRequestedFilter(
                    "https://*." + domain + "/*",
                    CoreWebView2WebResourceContext.All,
                    CoreWebView2WebResourceRequestSourceKinds.All);
            }

            core.WebResourceRequested += (s, e) =>
            {
                if (!AppSettings.Current.BlockTrackers)
                {
                    return;
                }

                try
                {
                    e.Response = core.Environment.CreateWebResourceResponse(
                        null, 403, "Blocked", "Content-Type: text/plain");
                }
                catch
                {
                    // İstek engellenemedi
                }
            };
        }
        catch
        {
            // Filtre eklenemedi
        }

        try
        {
            core.Settings.IsScriptEnabled = !AppSettings.Current.BlockScripts;
        }
        catch
        {
            // Ayar uygulanamadı
        }
    }
}
