using System;
using System.Collections.Generic;
using System.Linq;

namespace Zenit;

/// <summary>
/// İndirilen dosyaları kaydeder; menüden "İndirilenler" listesini
/// indirim başladığı anda gösterir (WebView2 DownloadStarting eventi ile doldurulur).
/// </summary>
public static class DownloadStore
{
    private static readonly List<string> _paths = new();

    public static void Add(string path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return;
        }

        lock (_paths)
        {
            if (!_paths.Contains(path))
            {
                _paths.Add(path);
            }
        }
    }

    public static IReadOnlyList<string> GetPaths()
    {
        lock (_paths)
        {
            return _paths.ToList();
        }
    }

    public static void Clear()
    {
        lock (_paths)
        {
            _paths.Clear();
        }
    }
}
