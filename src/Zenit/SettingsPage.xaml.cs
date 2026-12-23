using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System.Threading.Tasks;

namespace Zenit;

public sealed partial class SettingsPage : Page
{
    private bool _loading;

    public SettingsPage()
    {
        InitializeComponent();
        Load();
        // Sayfa onbellege alindigi icin her acilista guncel durumu yansit
        Loaded += (s, e) => Load();
    }

    private void Load()
    {
        _loading = true;
        try
        {
            HomeUrlBox.Text = AppSettings.Current.HomeUrl;
            UpdatesToggle.IsOn = AppSettings.Current.CheckUpdatesOnStartup;
            TrackerToggle.IsOn = AppSettings.Current.BlockTrackers;
            ScriptsToggle.IsOn = AppSettings.Current.BlockScripts;

            ToneClearRadio.IsChecked = AppSettings.Current.ThemeTone == "clear";
            ToneIceRadio.IsChecked = AppSettings.Current.ThemeTone == "ice";
            ToneSandRadio.IsChecked = AppSettings.Current.ThemeTone == "sand";
            ToneSageRadio.IsChecked = AppSettings.Current.ThemeTone == "sage";

            AccentBlueRadio.IsChecked = AppSettings.Current.AccentColor == "blue";
            AccentVioletRadio.IsChecked = AppSettings.Current.AccentColor == "violet";
            AccentGreenRadio.IsChecked = AppSettings.Current.AccentColor == "green";
            AccentOrangeRadio.IsChecked = AppSettings.Current.AccentColor == "orange";

            GlassToggle.IsOn = AppSettings.Current.UseGlass;
            CompactToggle.IsOn = AppSettings.Current.CompactLayout;
        }
        finally
        {
            _loading = false;
        }
    }

    private void Tone_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton { Tag: string tone } || !((RadioButton)sender).IsChecked.GetValueOrDefault())
        {
            return;
        }

        AppSettings.Current.ThemeTone = AppearanceService.NormalizeTone(tone);
        ApplyAppearance("Işık teması güncellendi.");
    }

    private void Accent_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton { Tag: string accent } || !((RadioButton)sender).IsChecked.GetValueOrDefault())
        {
            return;
        }

        AppSettings.Current.AccentColor = AppearanceService.NormalizeAccent(accent);
        ApplyAppearance("Vurgu rengi güncellendi.");
    }

    private void Glass_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        AppSettings.Current.UseGlass = GlassToggle.IsOn;
        ApplyAppearance(GlassToggle.IsOn ? "Buzlu cam açıldı." : "Buzlu cam kapatıldı.");
    }

    private void Compact_Toggled(object sender, RoutedEventArgs e)
    {
        if (_loading)
        {
            return;
        }

        AppSettings.Current.CompactLayout = CompactToggle.IsOn;
        ApplyAppearance(CompactToggle.IsOn ? "Kompakt yerleşim açıldı." : "Kompakt yerleşim kapatıldı.");
    }

    /// <summary>Görünüm değişikliğini hemen kaydeder ve tüm açık yüzeylere uygular.</summary>
    private void ApplyAppearance(string status)
    {
        if (_loading)
        {
            return;
        }

        AppearanceService.Apply();
        AppSettings.Save();
        (App.PrimaryWindow as MainWindow)?.ApplyAppearance();
        MainPage.Current?.ApplyAppearance();
        SavedText.Text = status;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        AppSettings.Current.HomeUrl = string.IsNullOrWhiteSpace(HomeUrlBox.Text) ? "https://www.google.com" : HomeUrlBox.Text.Trim();
        AppSettings.Current.CheckUpdatesOnStartup = UpdatesToggle.IsOn;
        AppSettings.Current.BlockTrackers = TrackerToggle.IsOn;
        AppSettings.Current.BlockScripts = ScriptsToggle.IsOn;
        AppSettings.Save();
        MainPage.Current?.ApplyPrivacySettings();
        SavedText.Text = "Kaydedildi.";
    }

    private void ResetDefaults_Click(object sender, RoutedEventArgs e)
    {
        var s = AppSettings.Current;
        s.HomeUrl = "https://www.google.com";
        s.CheckUpdatesOnStartup = true;
        s.BlockTrackers = true;
        s.BlockScripts = false;
        s.ThemeTone = "clear";
        s.AccentColor = "blue";
        s.UseGlass = true;
        s.CompactLayout = false;

        AppearanceService.Apply();
        AppSettings.Save();
        (App.PrimaryWindow as MainWindow)?.ApplyAppearance();
        MainPage.Current?.ApplyAppearance();
        MainPage.Current?.ApplyPrivacySettings();
        Load();
        SavedText.Text = "Varsayılan ayarlar geri yüklendi.";
    }

    /// <summary>Disk önbelleğini hemen temizler (profil klasörünü küçültür).</summary>
    private async void ClearCache_Click(object sender, RoutedEventArgs e)
    {
        var core = MainPage.Current?.ActiveCore;
        if (core is null)
        {
            SavedText.Text = "Aktif sekme yok.";
            return;
        }

        await core.Profile.ClearBrowsingDataAsync(CoreWebView2BrowsingDataKinds.DiskCache);
        SavedText.Text = "Önbellek temizlendi.";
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
