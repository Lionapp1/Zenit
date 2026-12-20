using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System.Linq;
using System.Threading.Tasks;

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
        TrackerToggle.IsOn = AppSettings.Current.BlockTrackers;
        ScriptsToggle.IsOn = AppSettings.Current.BlockScripts;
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
        AppSettings.Current.BlockTrackers = TrackerToggle.IsOn;
        AppSettings.Current.BlockScripts = ScriptsToggle.IsOn;
        foreach (var toggle in ExtensionsPanel.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<ToggleSwitch>()))
        {
            if (toggle.Tag is string id)
            {
                AppSettings.Current.Extensions[id] = toggle.IsOn;
            }
        }
        AppSettings.Save();
        MainPage.Current?.ApplyExtensionStates();
        MainPage.Current?.ApplyPrivacySettings();
        SavedText.Text = "Kaydedildi.";
    }

    /// <summary>Seçilen tarama verilerini temizler (WebView2 profil verileri + Zenit indirme listesi).</summary>
    private async void ClearData_Click(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 8, MinWidth = 360 };
        panel.Children.Add(new TextBlock
        {
            Text = "Silinecek verileri seçin. Çerezleri silerseniz sitelerdeki oturumlarınız kapanır.",
            FontSize = 12,
            Foreground = InternalUi.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
        });

        var history = new CheckBox { Content = "Gezinme geçmişi", IsChecked = true, Tag = CoreWebView2BrowsingDataKinds.BrowsingHistory };
        var cookies = new CheckBox { Content = "Çerezler ve oturumlar", IsChecked = true, Tag = CoreWebView2BrowsingDataKinds.Cookies };
        var cache = new CheckBox { Content = "Önbellek", IsChecked = true, Tag = CoreWebView2BrowsingDataKinds.DiskCache };
        var siteData = new CheckBox { Content = "Site verileri (localStorage, IndexedDB…)", IsChecked = true, Tag = CoreWebView2BrowsingDataKinds.AllDomStorage };
        var formData = new CheckBox { Content = "Form verileri", IsChecked = false, Tag = CoreWebView2BrowsingDataKinds.GeneralAutofill };
        var downloadHistory = new CheckBox { Content = "WebView2 indirme geçmişi", IsChecked = false, Tag = CoreWebView2BrowsingDataKinds.DownloadHistory };
        var zenitDownloads = new CheckBox { Content = "Zenit indirme listesi", IsChecked = false, Tag = "zenit-downloads" };

        foreach (var box in new[] { history, cookies, cache, siteData, formData, downloadHistory, zenitDownloads })
        {
            panel.Children.Add(box);
        }

        var dialog = new ContentDialog
        {
            Title = "Tarama verilerini temizle",
            Content = panel,
            PrimaryButtonText = "Temizle",
            CloseButtonText = "Vazgeç",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var kinds = (CoreWebView2BrowsingDataKinds)0;
        foreach (var box in new[] { history, cookies, cache, siteData, formData, downloadHistory })
        {
            if (box.IsChecked == true && box.Tag is CoreWebView2BrowsingDataKinds kind)
            {
                kinds |= kind;
            }
        }

        if (zenitDownloads.IsChecked == true)
        {
            DownloadStore.Clear();
        }

        if (kinds != (CoreWebView2BrowsingDataKinds)0)
        {
            var core = MainPage.Current?.ActiveCore;
            if (core is null)
            {
                SavedText.Text = "Aktif sekme yok; veriler temizlenemedi.";
                return;
            }

            await core.Profile.ClearBrowsingDataAsync(kinds);
        }

        SavedText.Text = "Tarama verileri temizlendi.";
    }
}
