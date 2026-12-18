using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Threading.Tasks;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Microsoft.Web.WebView2.Core;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Tarayici;

/// <summary>
/// The main content page displayed inside the application window.
/// It hosts a WebView2 control with a toolbar (back/forward/reload/home),
/// an address bar, a hamburger menu (settings, updates, app mode, about)
/// and an icon-based, context-aware right-click menu.
/// </summary>
public sealed partial class MainPage : Page
{
    private bool _isLoading;

    public MainPage()
    {
        InitializeComponent();
        InitializeWebViewAsync();
    }

    private async void InitializeWebViewAsync()
    {
        await BrowserView.EnsureCoreWebView2Async();

        // Her yerde açık (light) tema uyumu
        BrowserView.DefaultBackgroundColor = Microsoft.UI.Colors.White;

        var core = BrowserView.CoreWebView2;
        core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Light;
        core.SourceChanged += (s, e) => SyncBrowserState();
        core.NavigationStarting += (s, e) =>
        {
            _isLoading = true;
            SyncBrowserState();
        };
        core.NavigationCompleted += (s, e) =>
        {
            _isLoading = false;
            SyncBrowserState();
        };
        core.ContextMenuRequested += BrowserView_CoreWebView2_ContextMenuRequested;

        GoHome();
        CheckUpdatesOnStartupAsync();
    }

    // ----- Araç çubuğu -----

    private void BtnGeri_Click(object sender, RoutedEventArgs e) => BrowserView.GoBack();

    private void BtnIleri_Click(object sender, RoutedEventArgs e) => BrowserView.GoForward();

    private void BtnYenile_Click(object sender, RoutedEventArgs e) => BrowserView.Reload();

    private void BtnAnaSayfa_Click(object sender, RoutedEventArgs e) => GoHome();

    private void GoHome()
    {
        if (Uri.TryCreate(AppSettings.Current.HomeUrl, UriKind.Absolute, out var uri))
        {
            BrowserView.Source = uri;
        }
    }

    private void AddressBar_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            NavigateTo(AddressBar.Text);
        }
    }

    private void AddressBar_GotFocus(object sender, RoutedEventArgs e)
    {
        AddressBar.Text = GetCurrentUrl();
        AddressBar.SelectAll();
    }

    private void AddressBar_LostFocus(object sender, RoutedEventArgs e) => SyncBrowserState();

    private void NavigateTo(string urlText)
    {
        var text = (urlText ?? string.Empty).Trim();
        if (text.Length == 0)
        {
            return;
        }

        if (LooksLikeUrl(text))
        {
            if (!text.Contains("://"))
            {
                text = "https://" + text;
            }

            if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
            {
                BrowserView.Source = uri;
            }
        }
        else
        {
            BrowserView.Source = new Uri("https://www.google.com/search?q=" + Uri.EscapeDataString(text));
        }

        BrowserView.Focus(FocusState.Programmatic);
    }

    private static bool LooksLikeUrl(string text)
    {
        if (text.Contains("://"))
        {
            return true;
        }

        if (text.Contains(' '))
        {
            return false;
        }

        if (text.Contains('.'))
        {
            return true;
        }

        return text.StartsWith("localhost", StringComparison.OrdinalIgnoreCase) ||
               text.StartsWith("about:", StringComparison.OrdinalIgnoreCase);
    }

    private string GetCurrentUrl() => BrowserView.CoreWebView2?.Source ?? BrowserView.Source?.ToString() ?? string.Empty;

    /// <summary>Adres çubuğunu ve gezinme butonlarını güncel sayfaya göre eşitler.</summary>
    private void SyncBrowserState()
    {
        if (AddressBar.FocusState == FocusState.Unfocused)
        {
            AddressBar.Text = FormatUrlForDisplay(GetCurrentUrl());
        }

        BtnGeri.IsEnabled = BrowserView.CanGoBack;
        BtnIleri.IsEnabled = BrowserView.CanGoForward;
    }

    /// <summary>URL'yi adres çubuğunda sade göstermek için protokolü ve sondaki / işaretini gizler.</summary>
    private static string FormatUrlForDisplay(string url)
    {
        if (string.IsNullOrEmpty(url))
        {
            return string.Empty;
        }

        var text = url;
        if (text.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            text = text[8..];
        }
        else if (text.StartsWith("http://", StringComparison.OrdinalIgnoreCase))
        {
            text = text[7..];
        }

        if (text.Length > 1 && text.EndsWith('/'))
        {
            text = text[..^1];
        }

        return text;
    }

    // ----- Üç çizgi menü -----

    private async void MenuInstallApp_Click(object sender, RoutedEventArgs e)
    {
        var url = GetCurrentUrl();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return;
        }

        var defaultName = BrowserView.CoreWebView2?.DocumentTitle;
        if (string.IsNullOrWhiteSpace(defaultName))
        {
            defaultName = uri.Host;
        }

        var nameBox = new TextBox { Header = "Uygulama adı", Text = defaultName };
        var desktopToggle = new ToggleSwitch { Header = "Masaüstüne kısayol ekle", IsOn = true };
        var startToggle = new ToggleSwitch { Header = "Başlat menüsüne ekle", IsOn = true };

        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(nameBox);
        panel.Children.Add(desktopToggle);
        panel.Children.Add(startToggle);

        var dialog = new ContentDialog
        {
            Title = "Uygulama Olarak Yükle",
            Content = panel,
            PrimaryButtonText = "Yükle",
            CloseButtonText = "İptal",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var name = SanitizeFileName(nameBox.Text.Trim());
        if (name.Length == 0)
        {
            name = uri.Host;
        }

        var exePath = Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName ?? string.Empty;
        if (exePath.Length == 0)
        {
            await ShowMessageAsync("Uygulama Olarak Yükle", "Uygulama yolu bulunamadı.");
            return;
        }

        var arguments = "--app=" + uri;
        var created = new List<string>();

        try
        {
            if (desktopToggle.IsOn)
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), name + ".lnk");
                CreateShortcut(path, exePath, arguments);
                created.Add("Masaüstü");
            }

            if (startToggle.IsOn)
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), name + ".lnk");
                CreateShortcut(path, exePath, arguments);
                created.Add("Başlat menüsü");
            }
        }
        catch
        {
            await ShowMessageAsync("Uygulama Olarak Yükle", "Kısayol oluşturulamadı.");
            return;
        }

        await ShowMessageAsync("Uygulama Yüklendi",
            $"\"{name}\" yüklendi: {string.Join(", ", created)}\n\n" +
            "Kısayoldan açınca site araç çubuksuz pencerede açılır.");
    }

    /// <summary>Windows kısayolu (.lnk) oluşturur (PowerShell + WScript.Shell).</summary>
    private static void CreateShortcut(string shortcutPath, string targetPath, string arguments)
    {
        static string Quote(string value) => "'" + value.Replace("'", "''") + "'";

        var script =
            "$ws = New-Object -ComObject WScript.Shell; " +
            "$s = $ws.CreateShortcut(" + Quote(shortcutPath) + "); " +
            "$s.TargetPath = " + Quote(targetPath) + "; " +
            "$s.Arguments = " + Quote(arguments) + "; " +
            "$s.IconLocation = " + Quote(targetPath) + "; " +
            "$s.Save();";

        var process = Process.Start(new ProcessStartInfo
        {
            FileName = "powershell.exe",
            Arguments = "-NoProfile -NonInteractive -WindowStyle Hidden -Command \"" + script + "\"",
            UseShellExecute = false,
            CreateNoWindow = true,
        });
        process?.WaitForExit();
    }

    private static string SanitizeFileName(string name)
    {
        foreach (var c in Path.GetInvalidFileNameChars())
        {
            name = name.Replace(c, '-');
        }

        return name.Trim();
    }

    private void MenuSettings_Click(object sender, RoutedEventArgs e) => _ = ShowSettingsDialogAsync();

    private async Task ShowSettingsDialogAsync()
    {
        var homeBox = new TextBox
        {
            Header = "Ana sayfa adresi",
            Text = AppSettings.Current.HomeUrl,
        };
        var updateToggle = new ToggleSwitch
        {
            Header = "Açılışta güncellemeleri denetle",
            IsOn = AppSettings.Current.CheckUpdatesOnStartup,
        };

        var panel = new StackPanel { Spacing = 12 };
        panel.Children.Add(homeBox);
        panel.Children.Add(updateToggle);

        var dialog = new ContentDialog
        {
            Title = "Ayarlar",
            Content = panel,
            PrimaryButtonText = "Kaydet",
            CloseButtonText = "İptal",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var url = homeBox.Text.Trim();
        if (url.Length > 0)
        {
            if (!url.Contains("://"))
            {
                url = "https://" + url;
            }

            AppSettings.Current.HomeUrl = url;
        }

        AppSettings.Current.CheckUpdatesOnStartup = updateToggle.IsOn;
        AppSettings.Save();
    }

    private async void MenuUpdate_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var info = await UpdateService.CheckAsync();
            if (info is null)
            {
                await ShowMessageAsync("Güncelleme",
                    $"En güncel sürümü kullanıyorsunuz (v{UpdateService.CurrentVersion.ToString(3)}).");
                return;
            }

            await ShowUpdateDialogAsync(info);
        }
        catch
        {
            await ShowMessageAsync("Güncelleme", "Güncelleme denetlenemedi. İnternet bağlantınızı kontrol edin.");
        }
    }

    private async void MenuAbout_Click(object sender, RoutedEventArgs e)
    {
        await ShowMessageAsync("Tarayıcı",
            $"Tarayıcı v{UpdateService.CurrentVersion.ToString(3)}\n" +
            "WebView2 (Chromium) tabanlı masaüstü tarayıcı.\n" +
            "https://github.com/Lionapp1/Tarayici");
    }

    // ----- Güncelleme -----

    private async void CheckUpdatesOnStartupAsync()
    {
        try
        {
            if (!AppSettings.Current.CheckUpdatesOnStartup)
            {
                return;
            }

            // Sayfa yüklensin, sonra sessizce kontrol et
            await Task.Delay(TimeSpan.FromSeconds(3));

            var info = await UpdateService.CheckAsync();
            if (info is not null)
            {
                await ShowUpdateDialogAsync(info);
            }
        }
        catch
        {
            // Sessiz geç
        }
    }

    private async Task ShowUpdateDialogAsync(UpdateInfo info)
    {
        var dialog = new ContentDialog
        {
            Title = "Güncelleme mevcut",
            Content = $"Tarayıcı {info.Tag} yayınlandı (şu an v{UpdateService.CurrentVersion.ToString(3)}).\n" +
                      "Şimdi indirilip kurulsun mu?",
            PrimaryButtonText = "Güncelle",
            CloseButtonText = "Şimdi Değil",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var progressDialog = new ContentDialog
        {
            Title = "Güncelleme indiriliyor...",
            Content = new ProgressBar { IsIndeterminate = true },
            XamlRoot = XamlRoot,
        };

        _ = progressDialog.ShowAsync();

        string setupPath;
        try
        {
            setupPath = await UpdateService.DownloadAsync(info);
        }
        catch
        {
            progressDialog.Hide();
            await ShowMessageAsync("Güncelleme", "İndirme başarısız oldu. İnternet bağlantınızı kontrol edin.");
            return;
        }

        progressDialog.Hide();
        UpdateService.RunInstaller(setupPath);
        Application.Current.Exit();
    }

    private async Task ShowMessageAsync(string title, string message)
    {
        var dialog = new ContentDialog
        {
            Title = title,
            Content = message,
            CloseButtonText = "Tamam",
            XamlRoot = XamlRoot,
        };

        try
        {
            await dialog.ShowAsync();
        }
        catch
        {
            // Başka bir iletişim kutusu açık
        }
    }

    // ----- Sağ tık menüsü (ikonlu, bağlama göre) -----

    private void BrowserView_CoreWebView2_ContextMenuRequested(object sender, CoreWebView2ContextMenuRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        args.Handled = true;

        try
        {
            var flyout = BuildContextMenu(args.ContextMenuTarget);
            flyout.Closed += (s, e) => deferral.Complete();

            var position = args.Location;
            flyout.ShowAt(BrowserView, new FlyoutShowOptions
            {
                Position = new Point(position.X, position.Y),
                ShowMode = FlyoutShowMode.Standard,
            });
        }
        catch
        {
            deferral.Complete();
        }
    }

    private MenuFlyout BuildContextMenu(CoreWebView2ContextMenuTarget target)
    {
        var flyout = new MenuFlyout();

        // Gezinme
        if (_isLoading)
        {
            flyout.Items.Add(CreateItem("Durdur", Symbol.Stop, StopWeb));
        }
        else
        {
            flyout.Items.Add(CreateItem("Yenile", Symbol.Refresh, () => BrowserView.Reload()));
        }

        flyout.Items.Add(CreateItem("Geri", Symbol.Back, () => BrowserView.GoBack(), BrowserView.CanGoBack));
        flyout.Items.Add(CreateItem("İleri", Symbol.Forward, () => BrowserView.GoForward(), BrowserView.CanGoForward));
        flyout.Items.Add(CreateItem("Ana Sayfa", Symbol.Home, GoHome));

        // Bağlantı
        if (target.HasLinkUri)
        {
            var link = target.LinkUri;
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Bağlantıyı Aç", Symbol.Link, () => OpenUrl(link)));
            flyout.Items.Add(CreateItem("Bağlantı Adresini Kopyala", Symbol.Copy, () => CopyText(link)));
        }

        // Resim / video / ses
        if (target.HasSourceUri)
        {
            var source = target.SourceUri;
            var (openLabel, copyLabel) = target.Kind switch
            {
                CoreWebView2ContextMenuTargetKind.Image => ("Resmi Aç", "Resim Adresini Kopyala"),
                CoreWebView2ContextMenuTargetKind.Video => ("Videoyu Aç", "Video Adresini Kopyala"),
                CoreWebView2ContextMenuTargetKind.Audio => ("Sesi Aç", "Ses Adresini Kopyala"),
                _ => ("Kaynağı Aç", "Kaynak Adresini Kopyala"),
            };
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem(openLabel, Symbol.OpenFile, () => OpenUrl(source)));
            flyout.Items.Add(CreateItem(copyLabel, Symbol.Copy, () => CopyText(source)));
        }

        // Seçili metin
        if (target.HasSelection)
        {
            var selection = target.SelectionText;
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Kopyala", Symbol.Copy, () => CopyText(selection)));
            flyout.Items.Add(CreateItem("Seçimi Ara", Symbol.Find,
                () => OpenUrl("https://www.google.com/search?q=" + Uri.EscapeDataString(selection))));
        }

        // Metin girişi
        if (target.IsEditable)
        {
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Yapıştır", Symbol.Paste, PasteTextAsync));
        }

        // Her zaman
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Sayfa Adresini Kopyala", Symbol.Copy, CopyCurrentUrl));

        return flyout;
    }

    private static MenuFlyoutItem CreateItem(string text, Symbol icon, Action action, bool enabled = true)
    {
        var item = new MenuFlyoutItem
        {
            Text = text,
            Icon = new SymbolIcon(icon),
            IsEnabled = enabled,
        };
        item.Click += (s, e) => action();
        return item;
    }

    private void OpenUrl(string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            BrowserView.Source = uri;
        }
    }

    private static void CopyText(string text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        try
        {
            var package = new DataPackage();
            package.SetText(text);
            Clipboard.SetContent(package);
        }
        catch
        {
            // Pano erişimi başarısız oldu
        }
    }

    private void CopyCurrentUrl() => CopyText(GetCurrentUrl());

    // ----- Dur (çalışmayı durdur) -----

    private async void StopWeb()
    {
        try
        {
            await BrowserView.ExecuteScriptAsync("window.stop();");
        }
        catch
        {
            // WebView henüz hazır değil
        }
    }

    // ----- Metin yapıştırma (sağ tık menüsü) -----

    private async void PasteTextAsync()
    {
        try
        {
            var content = Clipboard.GetContent();
            if (!content.Contains(StandardDataFormats.Text))
            {
                return;
            }

            var text = await content.GetTextAsync();
            if (string.IsNullOrEmpty(text))
            {
                return;
            }

            var literal = System.Text.Json.JsonSerializer.Serialize(text);
            var script =
                "(function (t) {" +
                "  var el = document.activeElement;" +
                "  if (!el) { return; }" +
                "  if (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA') {" +
                "    var start = el.selectionStart == null ? el.value.length : el.selectionStart;" +
                "    var end = el.selectionEnd == null ? start : el.selectionEnd;" +
                "    el.value = el.value.slice(0, start) + t + el.value.slice(end);" +
                "    el.selectionStart = el.selectionEnd = start + t.length;" +
                "    el.dispatchEvent(new Event('input', { bubbles: true }));" +
                "  } else {" +
                "    document.execCommand('insertText', false, t);" +
                "  }" +
                "})(" + literal + ");";

            await BrowserView.ExecuteScriptAsync(script);
        }
        catch
        {
            // Yapıştırma başarısız oldu
        }
    }
}
