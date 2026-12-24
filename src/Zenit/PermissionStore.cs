using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zenit;

public sealed class SitePermissionEntry
{
    public string Origin { get; set; } = string.Empty;
    public string Permission { get; set; } = string.Empty; // camera, microphone, geolocation, notifications, clipboard-read, ...
    public string Decision { get; set; } = "ask"; // allow, deny, ask
    public DateTime UpdatedUtc { get; set; } = DateTime.UtcNow;
}

/// <summary>
/// Site izin kararlarını (izin ver / engelle) kalıcı olarak saklar.
/// Anahtar: origin + izin türü.
/// </summary>
public static class PermissionStore
{
    private static readonly List<SitePermissionEntry> _items = new();
    private static bool _loaded;

    public static event Action? Changed;

    private static string StorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "site-permissions.json");

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            if (!File.Exists(StorePath))
            {
                return;
            }

            var items = JsonSerializer.Deserialize<List<SitePermissionEntry>>(File.ReadAllText(StorePath));
            if (items is not null)
            {
                foreach (var item in items)
                {
                    if (string.IsNullOrWhiteSpace(item.Origin) || string.IsNullOrWhiteSpace(item.Permission))
                    {
                        continue;
                    }

                    item.Origin = NormalizeOrigin(item.Origin);
                    item.Permission = NormalizePermission(item.Permission);
                    item.Decision = NormalizeDecision(item.Decision);
                    _items.Add(item);
                }
            }
        }
        catch
        {
            // Bozuk dosya: yok say
        }
    }

    public static IReadOnlyList<SitePermissionEntry> All()
    {
        EnsureLoaded();
        return _items
            .OrderBy(x => x.Origin, StringComparer.OrdinalIgnoreCase)
            .ThenBy(x => x.Permission, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string? GetDecision(string origin, string permission)
    {
        EnsureLoaded();
        origin = NormalizeOrigin(origin);
        permission = NormalizePermission(permission);
        var item = _items.LastOrDefault(x =>
            string.Equals(x.Origin, origin, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Permission, permission, StringComparison.OrdinalIgnoreCase));
        return item?.Decision;
    }

    public static void Set(string origin, string permission, string decision)
    {
        EnsureLoaded();
        origin = NormalizeOrigin(origin);
        permission = NormalizePermission(permission);
        decision = NormalizeDecision(decision);

        _items.RemoveAll(x =>
            string.Equals(x.Origin, origin, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Permission, permission, StringComparison.OrdinalIgnoreCase));

        if (decision != "ask")
        {
            _items.Add(new SitePermissionEntry
            {
                Origin = origin,
                Permission = permission,
                Decision = decision,
                UpdatedUtc = DateTime.UtcNow,
            });
        }

        Save();
        Changed?.Invoke();
    }

    public static void Remove(string origin, string permission)
    {
        EnsureLoaded();
        origin = NormalizeOrigin(origin);
        permission = NormalizePermission(permission);
        var removed = _items.RemoveAll(x =>
            string.Equals(x.Origin, origin, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(x.Permission, permission, StringComparison.OrdinalIgnoreCase));
        if (removed > 0)
        {
            Save();
            Changed?.Invoke();
        }
    }

    public static void Clear()
    {
        EnsureLoaded();
        if (_items.Count == 0)
        {
            return;
        }
        _items.Clear();
        Save();
        Changed?.Invoke();
    }

    public static string NormalizeOrigin(string? origin)
    {
        if (string.IsNullOrWhiteSpace(origin))
        {
            return string.Empty;
        }

        if (Uri.TryCreate(origin, UriKind.Absolute, out var uri))
        {
            return uri.Scheme + "://" + uri.Host + (uri.IsDefaultPort ? string.Empty : ":" + uri.Port);
        }

        return origin.Trim().ToLowerInvariant();
    }

    public static string NormalizePermission(string? permission)
        => (permission ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "camera" or "microphone" or "geolocation" or "notifications" or "clipboard-read" or "midi" or "sensors" => (permission ?? string.Empty).Trim().ToLowerInvariant(),
            _ => (permission ?? "unknown").Trim().ToLowerInvariant()
        };

    public static string NormalizeDecision(string? decision)
        => decision?.Trim().ToLowerInvariant() switch
        {
            "allow" => "allow",
            "deny" => "deny",
            _ => "ask",
        };

    public static string DisplayName(string permission) => permission switch
    {
        "camera" => "Kamera",
        "microphone" => "Mikrofon",
        "geolocation" => "Konum",
        "notifications" => "Bildirimler",
        "clipboard-read" => "Pano okuma",
        "midi" => "MIDI cihazları",
        "sensors" => "Hareket sensörleri",
        "autoplay" => "Otomatik oynatma",
        "local-fonts" => "Yerel yazı tipleri",
        "window-management" => "Pencere yönetimi",
        _ => permission,
    };

    private static void Save()
    {
        try
        {
            Storage.WriteAtomic(StorePath, JsonSerializer.Serialize(_items));
        }
        catch
        {
            // Yazılamadı
        }
    }
}
