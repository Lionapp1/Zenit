using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zenit;

/// <summary>
/// Zenit içinden yapılan indirmeleri kalıcı olarak kaydeder. Listede yalnızca
/// uygulamadan indirilen dosyalar bulunur; Downloads klasörü taranmaz.
/// WebView2 DownloadStarting eventi ile doldurulur, diske yazılır ve
/// değiştiğinde <see cref="Changed"/> tetiklenir (gerçek zamanlı liste).
/// </summary>
public static class DownloadStore
{
    private static readonly List<string> _paths = new();
    private static bool _loaded;

    /// <summary>Liste değiştiğinde tetiklenir (indirme başladı/bitti/temizlendi).</summary>
    public static event Action? Changed;

    private static string StorePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "downloads.json");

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

            var items = JsonSerializer.Deserialize<List<string>>(File.ReadAllText(StorePath));
            if (items is null)
            {
                return;
            }

            foreach (var item in items)
            {
                if (!string.IsNullOrWhiteSpace(item) && !_paths.Contains(item))
                {
                    _paths.Add(item);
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
            Storage.WriteAtomic(StorePath, JsonSerializer.Serialize(_paths));
        }
        catch
        {
            // Kayıt yazılamadı
        }
    }

    public static void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        lock (_paths)
        {
            EnsureLoaded();
            if (!_paths.Contains(path))
            {
                _paths.Add(path);
                Save();
            }
        }

        Changed?.Invoke();
    }

    public static IReadOnlyList<string> GetPaths()
    {
        lock (_paths)
        {
            EnsureLoaded();
            return _paths.ToList();
        }
    }

    /// <summary>Geçici indirme yolunu (ör. .crdownload) tamamlanan dosya yoluyla değiştirir.</summary>
    public static void Replace(string oldPath, string newPath)
    {
        if (string.IsNullOrWhiteSpace(newPath))
        {
            return;
        }

        lock (_paths)
        {
            EnsureLoaded();
            if (!string.IsNullOrWhiteSpace(oldPath))
            {
                _paths.Remove(oldPath);
            }
            if (!_paths.Contains(newPath))
            {
                _paths.Add(newPath);
            }
            Save();
        }

        Changed?.Invoke();
    }

    public static void Remove(string path)
    {
        lock (_paths)
        {
            EnsureLoaded();
            if (_paths.Remove(path))
            {
                Save();
            }
        }

        Changed?.Invoke();
    }

    public static void Clear()
    {
        lock (_paths)
        {
            EnsureLoaded();
            _paths.Clear();
            Save();
        }

        Changed?.Invoke();
    }
}
