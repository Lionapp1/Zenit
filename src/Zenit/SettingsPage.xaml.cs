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
        // Sayfa onbellege alindigi icin her acilista guncel durumu yansit
        Loaded += (s, e) => Load();
    }

    private void Load()
    {
        HomeUrlBox.Text = AppSettings.Current.HomeUrl;
        UpdatesToggle.IsOn = AppSettings.Current.CheckUpdatesOnStartup;
        VersionText.Text = "Sürüm v" + UpdateService.CurrentVersion.ToString(3);

        ExtensionsPanel.Children.Clear();
        var first = true;
        foreach (var ext in ExtensionService.Discover())
        {
            if (!first)
            {
                ExtensionsPanel.Children.Add(InternalUi.Divider());
            }
            first = false;
            ExtensionsPanel.Children.Add(InternalUi.ExtensionRow(ext));
        }

        if (first)
        {
            ExtensionsPanel.Children.Add(new TextBlock
            {
                Text = "Yüklü eklenti yok.",
                Margin = new Thickness(16, 12, 16, 12),
                Foreground = InternalUi.SecondaryText,
            });
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.HomeUrl = string.IsNullOrWhiteSpace(HomeUrlBox.Text) ? "https://www.google.com" : HomeUrlBox.Text.Trim();
        AppSettings.Current.CheckUpdatesOnStartup = UpdatesToggle.IsOn;
        foreach (var toggle in ExtensionsPanel.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<ToggleSwitch>()))
        {
            if (toggle.Tag is string id)
            {
                AppSettings.Current.Extensions[id] = toggle.IsOn;
            }
        }
        AppSettings.Save();
        MainPage.Current?.ApplyExtensionStates();
        SavedText.Text = "Kaydedildi.";
    }
}
