using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Linq;

namespace Zenit;

public sealed partial class SettingsPage : Page
{
    public SettingsPage()
    {
        InitializeComponent();
        Load();
    }

    private void Load()
    {
        HomeUrlBox.Text = AppSettings.Current.HomeUrl;
        UpdatesToggle.IsOn = AppSettings.Current.CheckUpdatesOnStartup;
        VersionText.Text = "Sürüm v" + UpdateService.CurrentVersion.ToString(3);
        ExtensionsPanel.Children.Clear();
        foreach (var ext in ExtensionService.Discover())
        {
            var toggle = new ToggleSwitch
            {
                Header = ext.Name,
                IsOn = ExtensionService.IsEnabled(ext.Id),
                OnContent = "Açık",
                OffContent = "Kapalı",
                Tag = ext.Id,
            };
            ExtensionsPanel.Children.Add(toggle);
        }
        if (!ExtensionsPanel.Children.Any())
        {
            ExtensionsPanel.Children.Add(new TextBlock
            {
                Text = "Yüklü eklenti yok.",
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitSecondaryTextBrush"]
            });
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.HomeUrl = string.IsNullOrWhiteSpace(HomeUrlBox.Text) ? "https://www.google.com" : HomeUrlBox.Text.Trim();
        AppSettings.Current.CheckUpdatesOnStartup = UpdatesToggle.IsOn;
        foreach (var child in ExtensionsPanel.Children.OfType<ToggleSwitch>())
        {
            if (child.Tag is string id)
                AppSettings.Current.Extensions[id] = child.IsOn;
        }
        AppSettings.Save();
        SavedText.Text = "Kaydedildi.";
    }
}
