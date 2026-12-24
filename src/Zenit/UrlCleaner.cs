using System;
using System.Collections.Generic;
using System.Linq;

namespace Zenit;

/// <summary>
/// Paylaşım/izleme parametrelerini URL'den temizler (gizlilik + temiz link).
/// </summary>
public static class UrlCleaner
{
    private static readonly HashSet<string> TrackingParams = new(StringComparer.OrdinalIgnoreCase)
    {
        "utm_source", "utm_medium", "utm_campaign", "utm_term", "utm_content", "utm_id", "utm_name",
        "fbclid", "gclid", "dclid", "gbraid", "wbraid", "msclkid",
        "mc_cid", "mc_eid",
        "igshid", "ig_rid",
        "si", "feature", "pp",
        "ref_src", "ref_url",
        "_hsenc", "_hsmi", "_ga",
        "oly_enc_id", "oly_anon_id",
        "vero_id", "wickedid",
        "yclid", "twclid"
    };

    public static string Clean(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return url ?? string.Empty;
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)) return url;

        // Yalnızca http/https
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return url;

        var query = uri.Query;
        if (string.IsNullOrEmpty(query) || query == "?")
            return url;

        var kept = new List<string>();
        var changed = false;
        var q = query.TrimStart('?');
        foreach (var part in q.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = part.IndexOf('=');
            var name = eq >= 0 ? Uri.UnescapeDataString(part[..eq]) : Uri.UnescapeDataString(part);
            if (TrackingParams.Contains(name))
            {
                changed = true;
                continue;
            }
            kept.Add(part);
        }

        if (!changed) return url;

        var builder = new UriBuilder(uri)
        {
            Query = kept.Count == 0 ? string.Empty : string.Join("&", kept)
        };
        return builder.Uri.ToString();
    }
}
