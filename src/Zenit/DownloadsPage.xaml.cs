using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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

    private void Refresh()
    {
        var files = new List<string>();
        foreach (var path in DownloadStore.GetPaths())
            if (!string.IsNullOrWhiteSpace(path) && !files.Contains(path)) files.Add(path);
        if (Directory.Exists(GetDownloadsFolder()))
        {
            try
            {
                var dirFiles = Directory.GetFiles(GetDownloadsFolder()).ToList();
                dirFiles.Sort((a,b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                foreach (var file in dirFiles) if (!files.Contains(file)) files.Add(file);
            }
            catch { }
        }
        var display = files.Select(path =>
        {
            var name = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(name)) name = path;
            var status = path.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase) ? " (İndiriliyor...)" : (!File.Exists(path) ? " (Bulunamadı)" : "");
            return name + status + "  —  " + path;
        }).ToList();
        if (display.Count == 0) display.Add("Henüz indirme yok. Bir dosya indirdiğinizde burada görünecek.");
        DownloadsList.ItemsSource = display;
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e) => OpenFolder(GetDownloadsFolder());
    private void Refresh_Click(object sender, RoutedEventArgs e) => Refresh();
    private void Clear_Click(object sender, RoutedEventArgs e) { DownloadStore.Clear(); Refresh(); }

    private void OpenFile_Click(object sender, RoutedEventArgs e)
    {
        if (DownloadsList.SelectedItem is not string selected) return;
        var path = selected.Contains("  —  ") ? selected[(selected.LastIndexOf("  —  ") + 5)..] : selected;
        try
        {
            if (File.Exists(path)) Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
            else OpenFolder(GetDownloadsFolder());
        }
        catch { }
    }

    private static void OpenFolder(string folder)
    {
        try { if (Directory.Exists(folder)) Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + folder + "\"", UseShellExecute = true }); } catch { }
    }
}
