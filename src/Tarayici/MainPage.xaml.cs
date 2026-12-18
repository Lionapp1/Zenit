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
/// Each tab hosts its own WebView2; the toolbar, address bar and
/// right-click menu act on the active tab.
/// </summary>
public sealed partial class MainPage : Page
{
    private bool _isLoading;
    private bool _started;

    public MainPage()
    {
        InitializeComponent();
        Loaded += (s, e) =>
        {
            if (_started)
            {
                return;
            }

            _started = true;
            AddTab(AppSettings.Current.HomeUrl);
            CheckUpdatesOnStartupAsync();
        };
    }

    private WebView2? ActiveView => (Tabs.SelectedItem as TabViewItem)?.Tag as WebView2;

    // ----- Sekmeler -----

    private void AddTab(string url)
    {
        var webView = new WebView2
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        WebViewHost.Children.Add(webView);

        var header = new TextBlock
        {
            Text = "Yeni sekme",
            TextTrimming = TextTrimming.CharacterEllipsis,
        };

        var item = new TabViewItem
        {
            Header = header,
            Tag = webView,
            IsClosable = true,
        };

        Tabs.TabItems.Add(item);
        Tabs.SelectedItem = item;

        InitializeTabAsync(webView, item, url);
    }

    private async void InitializeTabAsync(WebView2 webView, TabViewItem item, string url)
    {
        try
        {
            await webView.EnsureCoreWebView2Async();
            if (!WebViewHost.Children.Contains(webView))
            {
                return; // sekme bu sırada kapatılmış
            }

            var core = webView.CoreWebView2;
            core.SourceChanged += (s, e) =>
            {
                if (IsActive(webView))
                {
                    SyncBrowserState();
                }
            };
            core.NavigationStarting += (s, e) =>
            {
                if (IsActive(webView))
                {
                    _isLoading = true;
                    SyncBrowserState();
                }
            };
            core.NavigationCompleted += (s, e) =>
            {
                if (IsActive(webView))
                {
                    _isLoading = false;
                    SyncBrowserState();
                }
            };
            core.DocumentTitleChanged += (s, e) => UpdateTabHeader(item, core.DocumentTitle);
            core.ContextMenuRequested += (s, args) => ShowContextMenu(webView, args);

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                webView.Source = uri;
            }
        }
        catch
        {
            // WebView başlatılamadı
        }
    }

    private static void UpdateTabHeader(TabViewItem item, string title)
    {
        if (item.Header is TextBlock header)
        {
            var text = string.IsNullOrWhiteSpace(title) ? "Yeni sekme" : title;
            header.Text = text;
            ToolTipService.SetToolTip(header, text);
        }
    }

    private bool IsActive(WebView2 webView) => ActiveView == webView;

    private void Tabs_AddTabButtonClick(TabView sender, object args)
    {
        AddTab(AppSettings.Current.HomeUrl);
        AddressBar.Focus(FocusState.Programmatic);
    }

    private void Tabs_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args) => CloseTab(args.Tab);

    private void CloseTab(TabViewItem item)
    {
        if (item.Tag is WebView2 webView)
        {
            try
            {
                webView.Close();
            }
            catch
            {
                // zaten kapanmış
            }

            WebViewHost.Children.Remove(webView);
        }

        Tabs.TabItems.Remove(item);

        if (Tabs.TabItems.Count == 0)
        {
            AddTab(AppSettings.Current.HomeUrl);
        }
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        var active = ActiveView;
        foreach (var child in WebViewHost.Children)
        {
            if (child is WebView2 view)
            {
                view.Visibility = view == active ? Visibility.Visible : Visibility.Collapsed;
            }
        }

        _isLoading = false;
        SyncBrowserState();
    }

    private void NewTabAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        AddTab(AppSettings.Current.HomeUrl);
        AddressBar.Focus(FocusState.Programmatic);
    }

    private void CloseTabAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (Tabs.SelectedItem is TabViewItem item)
        {
            CloseTab(item);
        }
    }

    // ----- Araç çubuğu -----

    private void BtnGeri_Click(object sender, RoutedEventArgs e) => ActiveView?.GoBack();

    private void BtnIleri_Click(object sender, RoutedEventArgs e) => ActiveView?.GoForward();

    private void BtnYenile_Click(object sender, RoutedEventArgs e) => ActiveView?.Reload();

    private void BtnAnaSayfa_Click(object sender, RoutedEventArgs e) => GoHome();

    private void GoHome()
    {
        if (ActiveView is { } view && Uri.TryCreate(AppSettings.Current.HomeUrl, UriKind.Absolute, out var uri))
        {
            view.Source = uri;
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
        var view = ActiveView;
        if (view is null)
        {
            return;
        }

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
                view.Source = uri;
            }
        }
        else
        {
            view.Source = new Uri("https://www.google.com/search?q=" + Uri.EscapeDataString(text));
        }

        view.Focus(FocusState.Programmatic);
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

    private string GetCurrentUrl()
    {
        var view = ActiveView;
        return view?.CoreWebView2?.Source ?? view?.Source?.ToString() ?? string.Empty;
    }

    /// <summary>Adres çubuğunu ve gezinme butonlarını aktif sekmeye göre eşitler.</summary>
    private void SyncBrowserState()
    {
        var view = ActiveView;

        if (AddressBar.FocusState == FocusState.Unfocused)
        {
            AddressBar.Text = FormatUrlForDisplay(GetCurrentUrl());
        }

        BtnGeri.IsEnabled = view?.CanGoBack == true;
        BtnIleri.IsEnabled = view?.CanGoForward == true;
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

    private void MenuNewTab_Click(object sender, RoutedEventArgs e)
    {
        AddTab(AppSettings.Current.HomeUrl);
        AddressBar.Focus(FocusState.Programmatic);
    }

    private async void MenuInstallApp_Click(object sender, RoutedEventArgs e)
    {
        var url = GetCurrentUrl();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return;
        }

        var defaultName = ActiveView?.CoreWebView2?.DocumentTitle;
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
                      "Şimdi indirilip kurulsun mu? Kurulumdan sonra uygulama yeniden açılacak.",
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
        UpdateService.InstallAndRestart(setupPath);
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

    private void ShowContextMenu(WebView2 webView, CoreWebView2ContextMenuRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        args.Handled = true;

        try
        {
            var flyout = BuildContextMenu(webView, args.ContextMenuTarget);
            flyout.Closed += (s, e) => deferral.Complete();

            var position = args.Location;
            flyout.ShowAt(webView, new FlyoutShowOptions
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

    private MenuFlyout BuildContextMenu(WebView2 view, CoreWebView2ContextMenuTarget target)
    {
        var flyout = new MenuFlyout();

        // Gezinme
        if (_isLoading)
        {
            flyout.Items.Add(CreateItem("Durdur", Symbol.Stop, () => StopWeb(view)));
        }
        else
        {
            flyout.Items.Add(CreateItem("Yenile", Symbol.Refresh, () => view.Reload()));
        }

        flyout.Items.Add(CreateItem("Geri", Symbol.Back, () => view.GoBack(), view.CanGoBack));
        flyout.Items.Add(CreateItem("İleri", Symbol.Forward, () => view.GoForward(), view.CanGoForward));
        flyout.Items.Add(CreateItem("Ana Sayfa", Symbol.Home, GoHome));

        // Bağlantı
        if (target.HasLinkUri)
        {
            var link = target.LinkUri;
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Bağlantıyı Aç", Symbol.Link, () => OpenUrl(view, link)));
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
            flyout.Items.Add(CreateItem(openLabel, Symbol.OpenFile, () => OpenUrl(view, source)));
            flyout.Items.Add(CreateItem(copyLabel, Symbol.Copy, () => CopyText(source)));
        }

        // Seçili metin
        if (target.HasSelection)
        {
            var selection = target.SelectionText;
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Kopyala", Symbol.Copy, () => CopyText(selection)));
            flyout.Items.Add(CreateItem("Seçimi Ara", Symbol.Find,
                () => OpenUrl(view, "https://www.google.com/search?q=" + Uri.EscapeDataString(selection))));
        }

        // Metin girişi
        if (target.IsEditable)
        {
            flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Yapıştır", Symbol.Paste, () => PasteTextAsync(view)));
        }

        // Her zaman
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Sayfa Adresini Kopyala", Symbol.Copy, () => CopyText(GetCurrentUrl())));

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

    private static void OpenUrl(WebView2 view, string url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            view.Source = uri;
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

    // ----- Dur (çalışmayı durdur) -----

    private async void StopWeb(WebView2 view)
    {
        try
        {
            await view.ExecuteScriptAsync("window.stop();");
        }
        catch
        {
            // WebView henüz hazır değil
        }
    }

    // ----- Metin yapıştırma (sağ tık menüsü) -----

    private async void PasteTextAsync(WebView2 view)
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

            await view.ExecuteScriptAsync(script);
        }
        catch
        {
            // Yapıştırma başarısız oldu
        }
    }
}
