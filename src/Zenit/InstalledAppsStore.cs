using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zenit;

/// <summary>“Uygulama Olarak Yükle” ile oluşturulan kısayol kaydı.</summary>
public sealed record InstalledApp(string Name, string Url, List<string> ShortcutPaths);

/// <summary>
/// Yüklenen web uygulamalarını (kısayollarını) kaydeder;
/// %LOCALAPPDATA%\Zenit\apps.json içinde saklanır ve kaldırmayı mümkün kılar.
/// </summary>
public static class InstalledAppsStore
{
    private static readonly List<InstalledApp> _items = new();
    private static bool _loaded;

    public static event Action? Changed;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "apps.json");

    private static void EnsureLoaded()
    {
        if (_loaded)
        {
            return;
        }

        _loaded = true;
        try
        {
            if (File.Exists(FilePath))
            {
                var items = JsonSerializer.Deserialize<List<InstalledApp>>(File.ReadAllText(FilePath));
                if (items is not null)
                {
                    _items.AddRange(items);
                }
            }
        }
        catch
        {
            // Bozuk kayıt: yok say
        }
    }

    private static void Save()
    {
        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(FilePath, JsonSerializer.Serialize(_items));
        }
        catch
        {
            // Kayıt yazılamadı
        }
    }

    public static IReadOnlyList<InstalledApp> GetAll()
    {
        lock (_items)
        {
            EnsureLoaded();
            return _items.ToList();
        }
    }

    public static void Add(InstalledApp app)
    {
        lock (_items)
        {
            EnsureLoaded();
            // Aynı uygulama yeniden yüklendiyse eski kaydı kaldır
            _items.RemoveAll(a => a.Name == app.Name && a.Url == app.Url);
            _items.Add(app);
            Save();
        }

        Changed?.Invoke();
    }

    public static void Remove(InstalledApp app)
    {
        lock (_items)
        {
            EnsureLoaded();
            _items.Remove(app);
            Save();
        }

        Changed?.Invoke();
    }
}
