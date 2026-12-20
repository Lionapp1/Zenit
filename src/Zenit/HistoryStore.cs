using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading;

namespace Zenit;

public sealed record HistoryEntry(string Url, string Title, DateTime VisitedUtc);

/// <summary>
/// Gezinme geçmişi; %LOCALAPPDATA%\Zenit\history.json içinde saklanır.
/// Disk yazımı 2 saniyede bir toplu yapılır (gezinmeyi yavaşlatmaz).
/// </summary>
public static class HistoryStore
{
    private const int MaxEntries = 500;

    private static readonly List<HistoryEntry> _items = new();
    private static readonly Timer SaveTimer = new(_ => SaveIfDirty(), null, 2000, 2000);
    private static bool _loaded;
    private static int _dirty;

    public static event Action? Changed;

    private static string FilePath => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "history.json");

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
                var items = JsonSerializer.Deserialize<List<HistoryEntry>>(File.ReadAllText(FilePath));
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

    private static void SaveIfDirty()
    {
        if (Interlocked.Exchange(ref _dirty, 0) == 0)
        {
            return;
        }

        string json;
        lock (_items)
        {
            EnsureLoaded();
            json = JsonSerializer.Serialize(_items);
        }

        try
        {
            var dir = Path.GetDirectoryName(FilePath);
            if (!string.IsNullOrEmpty(dir))
            {
                Directory.CreateDirectory(dir);
            }

            File.WriteAllText(FilePath, json);
        }
        catch
        {
            // Kayıt yazılamadı
        }
    }

    public static IReadOnlyList<HistoryEntry> GetAll()
    {
        lock (_items)
        {
            EnsureLoaded();
            return _items.ToList();
        }
    }

    public static void Add(string url, string title)
    {
        if (string.IsNullOrWhiteSpace(url) ||
            (!url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
             !url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)))
        {
            return;
        }

        lock (_items)
        {
            EnsureLoaded();
            var entry = new HistoryEntry(url, string.IsNullOrWhiteSpace(title) ? url : title, DateTime.UtcNow);

            // Aynı adres üst üste ziyaret edildiyse tekrar eklemek yerine güncelle
            if (_items.Count > 0 && _items[0].Url == url)
            {
                _items[0] = entry;
            }
            else
            {
                _items.Insert(0, entry);
                while (_items.Count > MaxEntries)
                {
                    _items.RemoveAt(_items.Count - 1);
                }
            }

            Interlocked.Exchange(ref _dirty, 1);
        }

        Changed?.Invoke();
    }

    public static void Remove(HistoryEntry entry)
    {
        lock (_items)
        {
            EnsureLoaded();
            _items.Remove(entry);
            Interlocked.Exchange(ref _dirty, 1);
        }

        Changed?.Invoke();
    }

    public static void Clear()
    {
        lock (_items)
        {
            EnsureLoaded();
            _items.Clear();
            Interlocked.Exchange(ref _dirty, 1);
        }

        SaveIfDirty();
        Changed?.Invoke();
    }
}
