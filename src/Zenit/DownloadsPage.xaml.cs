using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Zenit;

public sealed partial class DownloadsPage : Page
{
    public DownloadsPage()
    {
        InitializeComponent();
        FolderText.Text = "Klasör: " + GetDownloadsFolder();
        Loaded += (s, e) =>
        {
            DownloadStore.Changed += OnStoreChanged;
            Refresh();
        };
        Unloaded += (s, e) => DownloadStore.Changed -= OnStoreChanged;
    }

    /// <summary>İndirme listesi değiştiğinde (gerçek zamanlı) listeyi yeniler.</summary>
    private void OnStoreChanged() => DispatcherQueue.TryEnqueue(Refresh);

    private static string GetDownloadsFolder() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    private void Refresh()
    {
        var files = DownloadStore.GetPaths()
            .Where(p => !string.IsNullOrWhiteSpace(p))
            .Distinct()
            .ToList();

        DownloadsList.Items.Clear();
        CountText.Text = files.Count == 0 ? "Henüz indirme yok" : $"{files.Count} öğe";

        var empty = files.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        DownloadsList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
        if (empty)
        {
            return;
        }

        foreach (var path in files)
        {
            DownloadsList.Items.Add(Row(path));
        }
    }

    private void DownloadsList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Grid row && row.Tag is string path)
        {
            OpenFile(path);
        }
    }

    /// <summary>Sade satır: ikon + dosya adı/tür + boyut/durum + kaldır; tıklayınca açılır.</summary>
    private static Grid Row(string path)
    {
        var row = new Grid
        {
            Padding = new Thickness(10, 4, 8, 4),
            ColumnSpacing = 12,
            MinHeight = 48,
            Tag = path,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var name = Path.GetFileName(path);
        if (name.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase))
        {
            name = name[..^".crdownload".Length];
        }
        var ext = Path.GetExtension(name).TrimStart('.');
        var kind = string.IsNullOrWhiteSpace(ext) ? "Dosya" : ext.ToUpperInvariant() + " dosyası";

        var text = InternalUi.TextBlockStack(name, kind);
        Grid.SetColumn(text, 1);

        var status = new TextBlock
        {
            Text = StatusOf(path),
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(status, 2);

        var delete = InternalUi.GhostIconButton("\uE74D", 30, 12);
        AutomationProperties.SetName(delete, "İndirmeyi listeden kaldır");
        delete.Click += (s, e) => DownloadStore.Remove(path);
        Grid.SetColumn(delete, 3);

        row.Children.Add(InternalUi.IconTile("\uE8A5", 34, 15));
        row.Children.Add(text);
        row.Children.Add(status);
        row.Children.Add(delete);
        return row;
    }

    private static string StatusOf(string path)
    {
        if (path.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase))
        {
            return "İndiriliyor…";
        }

        if (!File.Exists(path))
        {
            return "Bulunamadı";
        }

        try
        {
            return FormatSize(new FileInfo(path).Length);
        }
        catch
        {
            return string.Empty;
        }
    }

    private static string FormatSize(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
        {
            return (bytes / (1024.0 * 1024 * 1024)).ToString("0.#") + " GB";
        }
        if (bytes >= 1024 * 1024)
        {
            return (bytes / (1024.0 * 1024)).ToString("0.#") + " MB";
        }
        if (bytes >= 1024)
        {
            return (bytes / 1024.0).ToString("0.#") + " KB";
        }
        return bytes + " B";
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(GetDownloadsFolder());

    private void Clear_Click(object sender, RoutedEventArgs e) => DownloadStore.Clear();

    private static void OpenFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            }
            else
            {
                OpenFolder(GetDownloadsFolder());
            }
        }
        catch
        {
            // Dosya açılamadı
        }
    }

    private static void OpenFolder(string folder)
    {
        try
        {
            if (Directory.Exists(folder))
            {
                Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + folder + "\"", UseShellExecute = true });
            }
        }
        catch
        {
            // Klasör açılamadı
        }
    }
}
