using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Zenit;

public sealed record Bookmark(string Url, string Title, DateTime AddedUtc);

/// <summary>
/// Favoriler; %LOCALAPPDATA%\Zenit\bookmarks.json içinde saklanır.
/// Değişince <see cref="Changed"/> tetiklenir (sayfalar anında güncellenir).
/// </summary>
public static class BookmarkStore
{
    private static readonly List<Bookmark> _items = new();
    private static bool _loaded;

    public static event Action? Changed;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "bookmarks.json");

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
                var items = JsonSerializer.Deserialize<List<Bookmark>>(File.ReadAllText(FilePath));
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
            Storage.WriteAtomic(FilePath, JsonSerializer.Serialize(_items));
        }
        catch
        {
            // Kayıt yazılamadı
        }
    }

    public static IReadOnlyList<Bookmark> GetAll()
    {
        lock (_items)
        {
            EnsureLoaded();
            return _items.ToList();
        }
    }

    public static bool Contains(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return false;
        }

        lock (_items)
        {
            EnsureLoaded();
            return _items.Any(b => b.Url == url);
        }
    }

    public static Bookmark? Get(string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return null;
        }

        lock (_items)
        {
            EnsureLoaded();
            return _items.FirstOrDefault(b => b.Url == url);
        }
    }

    public static void AddOrUpdate(string url, string title)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        lock (_items)
        {
            EnsureLoaded();
            var idx = _items.FindIndex(b => b.Url == url);
            if (idx >= 0)
            {
                _items[idx] = _items[idx] with { Title = string.IsNullOrWhiteSpace(title) ? url : title };
            }
            else
            {
                _items.Insert(0, new Bookmark(url, string.IsNullOrWhiteSpace(title) ? url : title, DateTime.UtcNow));
            }
            Save();
        }

        Changed?.Invoke();
    }

    /// <summary>Favoriyse kaldırır, değilse ekler.</summary>
    public static void Toggle(string url, string title)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        lock (_items)
        {
            EnsureLoaded();
            var existing = _items.FirstOrDefault(b => b.Url == url);
            if (existing is not null)
            {
                _items.Remove(existing);
            }
            else
            {
                _items.Insert(0, new Bookmark(url, string.IsNullOrWhiteSpace(title) ? url : title, DateTime.UtcNow));
            }

            Save();
        }

        Changed?.Invoke();
    }

    public static void Remove(string url)
    {
        lock (_items)
        {
            EnsureLoaded();
            _items.RemoveAll(b => b.Url == url);
            Save();
        }

        Changed?.Invoke();
    }

    public static void Clear()
    {
        lock (_items)
        {
            EnsureLoaded();
            _items.Clear();
            Save();
        }

        Changed?.Invoke();
    }
}
