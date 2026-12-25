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

            var tp = AppSettings.Current.TrackingProtection;
            TpOffRadio.IsChecked = tp == "off";
            TpBasicRadio.IsChecked = tp == "basic";
            TpBalancedRadio.IsChecked = tp == "balanced";
            TpStrictRadio.IsChecked = tp == "strict";
            DntToggle.IsOn = AppSettings.Current.SendDoNotTrack;
            ThirdPartyCookiesToggle.IsOn = AppSettings.Current.BlockThirdPartyCookies;
            HttpsOnlyToggle.IsOn = AppSettings.Current.HttpsOnlyMode;
            BlockPopupsToggle.IsOn = AppSettings.Current.BlockPopups;
            CleanTrackingUrlsToggle.IsOn = AppSettings.Current.CleanTrackingUrls;
            ScriptsToggle.IsOn = AppSettings.Current.BlockScripts;

            SavePasswordsToggle.IsOn = AppSettings.Current.SavePasswords;
            AutofillToggle.IsOn = AppSettings.Current.AutofillEnabled;
            UpdatePasswordCountText();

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

            UpdateDefaultBrowserStatus();
            var ver = $"Sürüm {UpdateService.CurrentVersion.ToString(3)}";
            UpdateStatusText.Text = $"{ver}. Yeni sürüm çıktığında bildirim gösterilir.";
            AboutVersionText.Text = $"{ver} · WebView2 tabanlı modern tarayıcı";
        }
        finally
        {
            _loading = false;
        }
    }

    private async void CheckUpdate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            UpdateStatusText.Text = "Güncellemeler denetleniyor...";
            var info = await UpdateService.CheckAsync();
            if (info is null)
            {
                UpdateStatusText.Text = $"Sürüm {UpdateService.CurrentVersion.ToString(3)}. Güncel.";
            }
            else
            {
                UpdateStatusText.Text = $"Yeni sürüm bulundu: {info.Version}. İndirme sayfası açılıyor...";
                MainPage.RequestManualUpdateCheck();
            }
        }
        catch
        {
            UpdateStatusText.Text = "Güncelleme denetlenemedi. Bağlantıyı kontrol edin.";
        }
    }

    private void UpdatePasswordCountText()
    {
        try
        {
            var count = PasswordStore.Count;
            PasswordsCountText.Text = count == 0
                ? "Bu cihazda kayıtlı parola yok."
                : $"Bu cihazda {count} kayıtlı parola var.";
        }
        catch
        {
            PasswordsCountText.Text = "Bu cihazda kaydedilmiş parolaları görüntüleyin ve yönetin.";
        }
    }

    private void UpdateDefaultBrowserStatus()
    {
        try
        {
            DefaultBrowserStatus.Text = DefaultBrowserService.IsDefaultBrowser()
                ? "Zenit şu anda varsayılan tarayıcınız."
                : "Zenit'i varsayılan tarayıcınız yapın.";
        }
        catch
        {
            DefaultBrowserStatus.Text = "Zenit'i varsayılan tarayıcınız yapın.";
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

        var tp = TpStrictRadio.IsChecked == true ? "strict"
            : TpBasicRadio.IsChecked == true ? "basic"
            : TpOffRadio.IsChecked == true ? "off"
            : "balanced";
        AppSettings.Current.TrackingProtection = tp;
        AppSettings.Current.BlockTrackers = tp != "off";
        AppSettings.Current.SendDoNotTrack = DntToggle.IsOn;
        AppSettings.Current.BlockThirdPartyCookies = ThirdPartyCookiesToggle.IsOn;
        AppSettings.Current.HttpsOnlyMode = HttpsOnlyToggle.IsOn;
        AppSettings.Current.BlockPopups = BlockPopupsToggle.IsOn;
        AppSettings.Current.CleanTrackingUrls = CleanTrackingUrlsToggle.IsOn;
        AppSettings.Current.BlockScripts = ScriptsToggle.IsOn;

        AppSettings.Current.SavePasswords = SavePasswordsToggle.IsOn;
        AppSettings.Current.AutofillEnabled = AutofillToggle.IsOn;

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
        s.TrackingProtection = "balanced";
        s.BlockScripts = false;
        s.BlockThirdPartyCookies = true;
        s.SendDoNotTrack = true;
        s.HttpsOnlyMode = false;
        s.BlockPopups = true;
        s.CleanTrackingUrls = true;
        s.SavePasswords = true;
        s.AutofillEnabled = true;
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

    private void DefaultBrowser_Click(object sender, RoutedEventArgs e)
    {
        var registered = DefaultBrowserService.RegisterAsBrowserCandidate();
        DefaultBrowserService.OpenDefaultAppsSettings();
        UpdateDefaultBrowserStatus();
        SavedText.Text = registered
            ? "Zenit kaydedildi. Açılan Windows ayarından Zenit'i varsayılan tarayıcı olarak seçin."
            : "Windows varsayılan uygulamalar ayarları açıldı. Zenit'i oradan varsayılan yapabilirsiniz.";
    }

    private async void SitePermissions_Click(object sender, RoutedEventArgs e)
    {
        var all = PermissionStore.All();
        var panel = new StackPanel { Spacing = 8, MinWidth = 420, MaxWidth = 520 };

        panel.Children.Add(new TextBlock
        {
            Text = "Siteler için verdiğiniz izin kararları. Bir kaydı kaldırırsanız site bir dahaki sefere tekrar sorar.",
            FontSize = 12,
            Foreground = InternalUi.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
        });

        var listPanel = new StackPanel { Spacing = 6 };
        void Rebuild()
        {
            listPanel.Children.Clear();
            var items = PermissionStore.All();
            if (items.Count == 0)
            {
                listPanel.Children.Add(new TextBlock
                {
                    Text = "Kayıtlı site izni yok.",
                    Foreground = InternalUi.SecondaryText,
                    Margin = new Thickness(0, 8, 0, 0),
                });
                return;
            }

            foreach (var item in items)
            {
                var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var text = new StackPanel { Spacing = 2 };
                string host;
                try { host = new Uri(item.Origin).Host; } catch { host = item.Origin; }
                text.Children.Add(new TextBlock { Text = host, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                text.Children.Add(new TextBlock
                {
                    Text = $"{PermissionStore.DisplayName(item.Permission)} · {(item.Decision == "allow" ? "İzin verildi" : "Engellendi")}",
                    FontSize = 12,
                    Foreground = InternalUi.SecondaryText,
                });
                Grid.SetColumn(text, 0);
                row.Children.Add(text);

                var remove = new Button { Content = "Kaldır", Tag = item };
                remove.Click += (s, args) =>
                {
                    if ((s as Button)?.Tag is SitePermissionEntry entry)
                    {
                        PermissionStore.Remove(entry.Origin, entry.Permission);
                        Rebuild();
                    }
                };
                Grid.SetColumn(remove, 1);
                row.Children.Add(remove);

                listPanel.Children.Add(row);
                listPanel.Children.Add(new Border { Height = 1, Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitRowDividerBrush"] });
            }
        }

        Rebuild();
        var scroll = new ScrollViewer { Content = listPanel, MaxHeight = 360, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(scroll);

        var clearAll = new Button { Content = "Tümünü temizle", Margin = new Thickness(0, 4, 0, 0) };
        clearAll.Click += (s, args) =>
        {
            PermissionStore.Clear();
            Rebuild();
        };
        panel.Children.Add(clearAll);

        var dialog = new ContentDialog
        {
            Title = "Site izinleri",
            Content = panel,
            CloseButtonText = "Kapat",
            XamlRoot = XamlRoot,
        };
        await dialog.ShowAsync();
    }

    private async void ManagePasswords_Click(object sender, RoutedEventArgs e)
    {
        var panel = new StackPanel { Spacing = 8, MinWidth = 420, MaxWidth = 540 };
        panel.Children.Add(new TextBlock
        {
            Text = "Kayıtlı parolalar bu cihazda yerel olarak saklanır. Parolayı görmek için göz simgesine tıklayın.",
            FontSize = 12,
            Foreground = InternalUi.SecondaryText,
            TextWrapping = TextWrapping.Wrap,
        });

        var listPanel = new StackPanel { Spacing = 6 };
        void Rebuild()
        {
            listPanel.Children.Clear();
            var items = PasswordStore.All();
            if (items.Count == 0)
            {
                listPanel.Children.Add(new TextBlock
                {
                    Text = "Kayıtlı parola yok.",
                    Foreground = InternalUi.SecondaryText,
                    Margin = new Thickness(0, 8, 0, 0),
                });
                return;
            }

            foreach (var item in items)
            {
                var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                string host;
                try { host = new Uri(item.Origin).Host; } catch { host = item.Origin; }

                var text = new StackPanel { Spacing = 2 };
                text.Children.Add(new TextBlock { Text = host, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis });
                text.Children.Add(new TextBlock { Text = string.IsNullOrWhiteSpace(item.Username) ? "(kullanıcı adı yok)" : item.Username, FontSize = 12, Foreground = InternalUi.SecondaryText, TextTrimming = TextTrimming.CharacterEllipsis });

                var passBlock = new TextBlock { Text = "••••••••", FontSize = 12, Foreground = InternalUi.SecondaryText };
                text.Children.Add(passBlock);
                Grid.SetColumn(text, 0);
                row.Children.Add(text);

                var reveal = new Button { Content = "Göster", Tag = (item, passBlock, false) };
                reveal.Click += (s, args) =>
                {
                    if ((s as Button)?.Tag is not (PasswordEntry entry, TextBlock tb, bool shown)) return;
                    if (!shown)
                    {
                        var pwd = PasswordStore.FindForOrigin(entry.Origin).FirstOrDefault(x => x.Username == entry.Username).Password;
                        tb.Text = pwd ?? "";
                        ((Button)s).Content = "Gizle";
                        ((Button)s).Tag = (entry, tb, true);
                    }
                    else
                    {
                        tb.Text = "••••••••";
                        ((Button)s).Content = "Göster";
                        ((Button)s).Tag = (entry, tb, false);
                    }
                };
                Grid.SetColumn(reveal, 1);
                row.Children.Add(reveal);

                var remove = new Button { Content = "Sil", Tag = item };
                remove.Click += (s, args) =>
                {
                    if ((s as Button)?.Tag is PasswordEntry entry)
                    {
                        PasswordStore.Remove(entry.Origin, entry.Username);
                        Rebuild();
                        UpdatePasswordCountText();
                    }
                };
                Grid.SetColumn(remove, 2);
                row.Children.Add(remove);

                listPanel.Children.Add(row);
                listPanel.Children.Add(new Border { Height = 1, Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitRowDividerBrush"] });
            }
        }

        Rebuild();
        var scroll = new ScrollViewer { Content = listPanel, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        panel.Children.Add(scroll);

        var clearAll = new Button { Content = "Tüm parolaları sil", Margin = new Thickness(0, 4, 0, 0) };
        clearAll.Click += (s, args) =>
        {
            PasswordStore.Clear();
            Rebuild();
            UpdatePasswordCountText();
        };
        panel.Children.Add(clearAll);

        var dialog = new ContentDialog
        {
            Title = "Kayıtlı parolalar",
            Content = panel,
            CloseButtonText = "Kapat",
            XamlRoot = XamlRoot,
        };
        await dialog.ShowAsync();
        UpdatePasswordCountText();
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
        var passwords = new CheckBox { Content = "Kayıtlı parolalar (Zenit)", IsChecked = false, Tag = "zenit-passwords" };
        var permissions = new CheckBox { Content = "Site izin kararları", IsChecked = false, Tag = "zenit-permissions" };
        var downloadHistory = new CheckBox { Content = "WebView2 indirme geçmişi", IsChecked = false, Tag = CoreWebView2BrowsingDataKinds.DownloadHistory };
        var zenitDownloads = new CheckBox { Content = "Zenit indirme listesi", IsChecked = false, Tag = "zenit-downloads" };

        foreach (var box in new[] { history, cookies, cache, siteData, formData, passwords, permissions, downloadHistory, zenitDownloads })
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

        if (passwords.IsChecked == true)
        {
            PasswordStore.Clear();
            UpdatePasswordCountText();
        }

        if (permissions.IsChecked == true)
        {
            PermissionStore.Clear();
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
