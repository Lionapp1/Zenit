using System;
using System.Collections.Generic;
using Microsoft.Web.WebView2.Core;

namespace Zenit;

/// <summary>
/// Gizlilik: bilinen reklam/izleyici alan adlarını engeller, WebView2 izleme
/// korumasını yapılandırır ve tarayıcı ayarlarını uygular. Tüm WebView2
/// örneklerinde (sekme ve uygulama modu) ortaktır.
/// </summary>
public static class PrivacyService
{
    // Temel (basic): en yaygın reklam/ağ izleyicileri
    private static readonly string[] BasicTrackerDomains =
    {
        "doubleclick.net",
        "googlesyndication.com",
        "googleadservices.com",
        "adservice.google.com",
        "google-analytics.com",
        "googletagmanager.com",
        "amazon-adsystem.com",
        "connect.facebook.net",
        "criteo.com",
        "criteo.net",
        "taboola.com",
        "outbrain.com",
        "adnxs.com",
        "rubiconproject.com",
        "pubmatic.com",
        "openx.net",
        "googletagservices.com",
        "adform.net",
        "serving-sys.com",
    };

    // Dengeli (balanced): temel + yaygın ölçüm/sosyal izleyiciler
    private static readonly string[] BalancedExtraDomains =
    {
        "scorecardresearch.com",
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
        "bat.bing.com",
        "pixel.facebook.com",
        "analytics.twitter.com",
        "ads-twitter.com",
        "snap.licdn.com",
        "px.ads.linkedin.com",
        "mc.yandex.ru",
        "ads.yahoo.com",
        "newrelic.com",
        "nr-data.net",
        "branch.io",
        "demdex.net",
        "everesttech.net",
        "bluekai.com",
        "krxd.net",
        "mathtag.com",
    };

    // Sıkı (strict): dengeli + agresif reklam/ağ ve parmak izi izleyicileri
    private static readonly string[] StrictExtraDomains =
    {
        "fingerprintjs.com",
        "fpnpmcdn.net",
        "cdn.mouseflow.com",
        "fullstory.com",
        "sentry.io",
        "bugsnag.com",
        "optimizely.com",
        "crazyegg.com",
        "chartbeat.com",
        "clicktale.net",
        "luckyorange.com",
        "inspectlet.com",
        "adsrvr.org",
        "advertising.com",
        "atdmt.com",
        "serving-sys.com",
        "2mdn.net",
        "adform.net",
        "bidswitch.net",
        "contextweb.com",
        "lijit.com",
        "onetag-sys.com",
        "rlcdn.com",
        "tapad.com",
        "turn.com",
        "yieldmo.com",
        "zemanta.com",
        "33across.com",
    };

    private static string[] DomainsForLevel(string level)
    {
        var list = new List<string>(BasicTrackerDomains);
        if (level is "balanced" or "strict")
        {
            list.AddRange(BalancedExtraDomains);
        }
        if (level == "strict")
        {
            list.AddRange(StrictExtraDomains);
        }
        return list.ToArray();
    }

    /// <summary>Seçili düzey için engellenecek alan adları (dışarıdan sayaç/rapor için).</summary>
    public static string[] CurrentDomains() => DomainsForLevel(AppSettings.Current.TrackingProtection);

    /// <summary>İzleme koruması, DNT, çerez ve betik ayarlarını bu WebView'e uygular.</summary>
    public static void Apply(CoreWebView2 core)
    {
        try
        {
            // Tüm düzeylerde filtreleri kaydet; gerçek engelleme seviyeye göre yapılır.
            foreach (var domain in DomainsForLevel("strict"))
            {
                core.AddWebResourceRequestedFilter("https://" + domain + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
                core.AddWebResourceRequestedFilter("https://*." + domain + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
                core.AddWebResourceRequestedFilter("http://" + domain + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
                core.AddWebResourceRequestedFilter("http://*." + domain + "/*", CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.All);
            }

            core.WebResourceRequested += (s, e) =>
            {
                var level = AppSettings.Current.TrackingProtection;
                if (!AppSettings.Current.BlockTrackers || level == "off")
                {
                    return;
                }

                try
                {
                    var uri = new Uri(e.Request.Uri);
                    if (!IsBlockedHost(uri.Host, level))
                    {
                        return;
                    }

                    e.Response = core.Environment.CreateWebResourceResponse(null, 403, "Blocked", "Content-Type: text/plain");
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

        ApplySettings(core);
        ApplyNativeTrackingPrevention(core);
    }

    /// <summary>Değişken ayarları (betik, DNT, çerez, otomatik doldurma) uygular.</summary>
    public static void ApplySettings(CoreWebView2 core)
    {
        try
        {
            core.Settings.IsScriptEnabled = !AppSettings.Current.BlockScripts;
        }
        catch { }

        try
        {
            core.Settings.IsGeneralAutofillEnabled = AppSettings.Current.AutofillEnabled;
            core.Settings.IsPasswordAutosaveEnabled = false; // Kendi parola yöneticimizi kullanıyoruz
        }
        catch { }

        try
        {
            // Üçüncü taraf çerezler (yeni WebView2 sürümlerinde)
            var cookieProp = core.Settings.GetType().GetProperty("IsThirdPartyCookiesEnabled");
            if (cookieProp is not null && cookieProp.CanWrite)
            {
                cookieProp.SetValue(core.Settings, !AppSettings.Current.BlockThirdPartyCookies);
            }
        }
        catch { }

        try
        {
            // WebView2'nin yerleşik izleme koruması (Edge altyapısı)
            core.Settings.IsWebMessageEnabled = true;
        }
        catch { }

        ApplyNativeTrackingPrevention(core);
    }

    /// <summary>WebView2'nin yerleşik izleme koruma düzeyini ayarlar (varsa).</summary>
    public static void ApplyNativeTrackingPrevention(CoreWebView2 core)
    {
        try
        {
            var profile = core.Profile;
            var prop = profile.GetType().GetProperty("PreferredTrackingPreventionLevel");
            if (prop is null || !prop.CanWrite)
            {
                return;
            }

            var enumType = prop.PropertyType;
            var name = AppSettings.Current.TrackingProtection switch
            {
                "off" => "None",
                "basic" => "Basic",
                "strict" => "Strict",
                _ => "Balanced",
            };

            var value = Enum.Parse(enumType, name);
            prop.SetValue(profile, value);
        }
        catch
        {
            // Eski WebView2: özellik yok, yalnızca alan adı filtresi kullanılır
        }
    }

    /// <summary>Belgeye eklenecek DNT/GPC betiği (hafif).</summary>
    public static string BuildPrivacyScript()
    {
        if (!AppSettings.Current.SendDoNotTrack)
        {
            return string.Empty;
        }

        return @"(() => {
  try {
    Object.defineProperty(navigator, 'globalPrivacyControl', { get: () => true, configurable: true });
  } catch (e) {}
  try {
    Object.defineProperty(navigator, 'doNotTrack', { get: () => '1', configurable: true });
  } catch (e) {}
})();";
    }

    private static bool IsBlockedHost(string host, string level)
    {
        // Hızlı yol: yalnızca seçili düzeyin listesini kontrol et
        foreach (var domain in DomainsForLevel(level))
        {
            if (host.Equals(domain, StringComparison.OrdinalIgnoreCase) ||
                host.EndsWith("." + domain, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }
}
