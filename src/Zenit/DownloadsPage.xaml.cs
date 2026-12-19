using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using System;
using System.Collections.Generic;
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
        Refresh();
    }

    private static string GetDownloadsFolder() => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

    private static Brush Secondary => (Brush)Application.Current.Resources["ZenitSecondaryTextBrush"];

    private static Brush Accent => (Brush)Application.Current.Resources["ZenitAccentBrush"];

    /// <summary>DownloadStore + Downloads klasöründeki benzersiz dosya yolları (en yeni önce).</summary>
    private static List<string> CollectPaths()
    {
        var files = new List<string>();
        foreach (var path in DownloadStore.GetPaths())
        {
            if (!string.IsNullOrWhiteSpace(path) && !files.Contains(path))
            {
                files.Add(path);
            }
        }

        if (Directory.Exists(GetDownloadsFolder()))
        {
            try
            {
                var dirFiles = Directory.GetFiles(GetDownloadsFolder()).ToList();
                dirFiles.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                foreach (var file in dirFiles)
                {
                    if (!files.Contains(file))
                    {
                        files.Add(file);
                    }
                }
            }
            catch
            {
                // Klasör okunamadı
            }
        }

        return files;
    }

    private void Refresh()
    {
        var files = CollectPaths();
        DownloadsList.Items.Clear();

        if (files.Count == 0)
        {
            CountText.Text = "Henüz indirme yok";
            var empty = new StackPanel
            {
                Spacing = 6,
                Padding = new Thickness(24),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            empty.Children.Add(new FontIcon
            {
                Glyph = "\uE896",
                FontSize = 28,
                Foreground = Secondary,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            empty.Children.Add(new TextBlock
            {
                Text = "Bir dosya indirdiğinizde burada görünecek.",
                FontSize = 13,
                Foreground = Secondary,
                HorizontalAlignment = HorizontalAlignment.Center,
            });
            DownloadsList.Items.Add(empty);
            return;
        }

        CountText.Text = $"{files.Count} öğe";
        foreach (var path in files)
        {
            DownloadsList.Items.Add(BuildRow(path));
        }
    }

    private static Grid BuildRow(string path)
    {
        var row = new Grid
        {
            Padding = new Thickness(12, 8, 12, 8),
            ColumnSpacing = 12,
            Tag = path,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new FontIcon
        {
            Glyph = "\uE8A5",
            FontSize = 18,
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Accent,
        };

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = Path.GetFileName(path),
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 480,
        });
        text.Children.Add(new TextBlock
        {
            Text = Path.GetDirectoryName(path) ?? string.Empty,
            FontSize = 11,
            Foreground = Secondary,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 480,
        });

        string status;
        if (path.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase))
        {
            status = "İndiriliyor…";
        }
        else if (!File.Exists(path))
        {
            status = "Bulunamadı";
        }
        else
        {
            try
            {
                status = FormatSize(new FileInfo(path).Length);
            }
            catch
            {
                status = string.Empty;
            }
        }

        var statusText = new TextBlock
        {
            Text = status,
            FontSize = 12,
            Foreground = Secondary,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(statusText, 2);

        row.Children.Add(icon);
        row.Children.Add(text);
        row.Children.Add(statusText);
        return row;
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

    private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();

    private void Clear_Click(object sender, RoutedEventArgs e)
    {
        DownloadStore.Clear();
        Refresh();
    }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        if (DownloadsList.SelectedItem is not Grid row || row.Tag is not string path)
        {
            return;
        }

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
