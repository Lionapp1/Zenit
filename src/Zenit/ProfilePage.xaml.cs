using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Diagnostics;
using System.IO;

namespace Zenit;

public sealed partial class ProfilePage : Page
{
    public ProfilePage()
    {
        InitializeComponent();
        ProfilePathText.Text = WebViewEnvironment.UserDataFolder;
        DownloadsPathText.Text = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    private void OpenProfile_Click(object sender, RoutedEventArgs e) => OpenFolder(WebViewEnvironment.UserDataFolder);

    private void OpenDownloads_Click(object sender, RoutedEventArgs e) =>
        OpenFolder(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads"));

    private void OpenGoogle_Click(object sender, RoutedEventArgs e) => MainPage.Current?.NavigateTo("https://myaccount.google.com/");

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
