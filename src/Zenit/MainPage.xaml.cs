using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Microsoft.Web.WebView2.Core;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Zenit;

/// <summary>
/// The main content page displayed inside the application window.
/// Each tab hosts its own WebView2; the toolbar, address bar and
/// right-click menu act on the active tab.
/// </summary>
public sealed partial class MainPage : Page
{
    private bool _isLoading;
    private bool _started;
    private int _sessionSavePending;
    private readonly System.Collections.Generic.Dictionary<WebView2, string> _internalUrls = new();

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
            RestoreSession();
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
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 150,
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
            await webView.EnsureCoreWebView2Async(await WebViewEnvironment.GetAsync());
            if (!WebViewHost.Children.Contains(webView))
            {
                return; // sekme bu sırada kapatılmış
            }

            var core = webView.CoreWebView2;
            ApplyBrowserIdentity(core);
            _ = core.AddScriptToExecuteOnDocumentCreatedAsync(UiEnhanceScript);
            foreach (var extensionScript in ExtensionService.GetEnabledScripts())
            {
                _ = core.AddScriptToExecuteOnDocumentCreatedAsync(extensionScript);
            }
            _ = core.AddScriptToExecuteOnDocumentCreatedAsync(ContextMenuScript);
            core.WebMessageReceived += (s, e) => OnWebMessage(webView, e);
            core.SourceChanged += (s, e) =>
            {
                var src = webView.CoreWebView2?.Source ?? string.Empty;
                if (!string.IsNullOrEmpty(src) && !src.StartsWith("about:blank", StringComparison.OrdinalIgnoreCase))
                {
                    _internalUrls.Remove(webView);
                }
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
                if (!e.IsSuccess)
                {
                    _ = ShowMessageAsync("Sayfa Yüklensemedi", "Geçersiz URL veya ağ hatası.");
                }

                if (IsActive(webView))
                {
                    _isLoading = false;
                    SyncBrowserState();
                }

                SaveSession();
            };
            core.DocumentTitleChanged += (s, e) => UpdateTabHeader(item, core.DocumentTitle);
            core.FaviconChanged += (s, e) => _ = UpdateTabIconAsync(webView, item);
            core.ContextMenuRequested += (s, args) => ShowContextMenu(webView, args);
            core.NewWindowRequested += (s, e) =>
            {
                // Yeni pencere isteklerini uygulama içinde yeni sekmede aç
                if (!string.IsNullOrWhiteSpace(e.Uri))
                {
                    e.Handled = true;
                    var deferral = e.GetDeferral();
                    try
                    {
                        DispatcherQueue.TryEnqueue(() =>
                        {
                            AddTab(e.Uri);
                            deferral.Complete();
                        });
                    }
                    catch
                    {
                        deferral.Complete();
                    }
                }
            };
            core.DownloadStarting += (s, e) =>
            {
                // Varsayılan indirme davranışını koru; yolu kaydet
                var op = e.DownloadOperation;
                void SavePath()
                {
                    var p = op.ResultFilePath;
                    if (!string.IsNullOrWhiteSpace(p))
                    {
                        DownloadStore.Add(p);
                    }
                }

                if (!string.IsNullOrWhiteSpace(e.ResultFilePath))
                {
                    DownloadStore.Add(e.ResultFilePath);
                }

                op.StateChanged += (s2, e2) => SavePath();
                SavePath();
            };

            if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                webView.Source = uri;
            }
        }
        catch
        {
            _ = ShowMessageAsync("WebView Başlatılamadı", "WebView2 başlatılamadı. WebView2 runtime yüklü olabilir mi?");
        }
    }

    private void UpdateTabHeader(TabViewItem item, string title)
    {
        if (item.Header is TextBlock header)
        {
            var text = string.IsNullOrWhiteSpace(title) ? "Yeni sekme" : title;
            header.Text = text;
            ToolTipService.SetToolTip(header, text);
        }

        if (Tabs.SelectedItem is TabViewItem selectedTab && selectedTab == item)
        {
            UpdateWindowTitle();
        }
    }

    /// <summary>Pencere başlığını (görev çubuğu) aktif sekmeye göre günceller.</summary>
    private void UpdateWindowTitle()
    {
        if (App.PrimaryWindow is not { } window)
        {
            return;
        }

        var title = (Tabs.SelectedItem as TabViewItem)?.Header is TextBlock header ? header.Text : string.Empty;
        window.Title = string.IsNullOrWhiteSpace(title) || title == "Yeni sekme" ? "Zenit" : $"{title} - Zenit";
    }

    /// <summary>Açık sekmeleri kaydeder; yeniden açılışta ve güncelleme sonrası geri yüklenir.</summary>
    private async void SaveSession()
    {
        var urls = new List<string>();
        var activeIndex = 0;

        foreach (var obj in Tabs.TabItems)
        {
            if (obj is not TabViewItem item || item.Tag is not WebView2 view)
            {
                continue;
            }

            var url = view.CoreWebView2?.Source ?? string.Empty;
            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (Tabs.SelectedItem is TabViewItem selectedTab && selectedTab == item)
                {
                    activeIndex = urls.Count;
                }

                urls.Add(url);
            }
        }

        if (urls.Count == 0)
        {
            return;
        }

        var seq = System.Threading.Interlocked.Increment(ref _sessionSavePending);
        try
        {
            await Task.Delay(800);
        }
        catch
        {
            return;
        }

        if (seq != _sessionSavePending)
        {
            return;
        }

        var snapshot = new List<string>(urls);
        var index = activeIndex;
        _ = Task.Run(() => SessionState.Save(snapshot, index));
    }

    private void RestoreSession()
    {
        var session = SessionState.Load();
        if (session.Urls.Count > 0)
        {
            var count = Math.Min(session.Urls.Count, 10);
            for (var i = 0; i < count; i++)
            {
                AddTab(session.Urls[i]);
            }

            var index = Math.Clamp(session.ActiveIndex, 0, Tabs.TabItems.Count - 1);
            Tabs.SelectedItem = Tabs.TabItems[index];
            return;
        }

        AddTab(AppSettings.Current.HomeUrl);
    }

    /// <summary>Sekme ikonunu sitenin favicon'u ile günceller.</summary>
    private static async Task UpdateTabIconAsync(WebView2 webView, TabViewItem item)
    {
        try
        {
            var core = webView.CoreWebView2;
            if (core is null)
            {
                return;
            }

            using var stream = await core.GetFaviconAsync(CoreWebView2FaviconImageFormat.Png);
            if (stream is null)
            {
                return;
            }

            using var memory = new MemoryStream();
            using (var netStream = stream.AsStreamForRead())
            {
                await netStream.CopyToAsync(memory);
            }

            memory.Position = 0;

            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(memory.AsRandomAccessStream());
            item.IconSource = new ImageIconSource { ImageSource = bitmap };
        }
        catch
        {
            // Favicon alınamadı
        }
    }

    private bool IsActive(WebView2 webView) => ActiveView == webView;

    // ----- Tarayıcı kimliği ve her yerde sağ tık -----

    /// <summary>Edge kimliğini gizler; siteler Zenit'i Chrome gibi görür (ör. Google'ın "Chrome'a geç" uyarısı çıkmaz).</summary>
    private static void ApplyBrowserIdentity(CoreWebView2 core)
    {
        var userAgent = core.Settings.UserAgent;
        var edgeIndex = userAgent.IndexOf(" Edg/", StringComparison.Ordinal);
        if (edgeIndex > 0)
        {
            core.Settings.UserAgent = userAgent[..edgeIndex];
        }
    }

    /// <summary>Kaydırma çubuğunu ince/modern yapar (uyumlu, siteleri bozmaz).</summary>
    private const string UiEnhanceScript =
        "(function () {" +
        "  if (window.__zenitUiEnhance) { return; }" +
        "  window.__zenitUiEnhance = true;" +
        "  function inject(){" +
        "    try {" +
        "      if (document.getElementById('zenit-ui-enhance')) return;" +
        "      var style = document.createElement('style');" +
        "      style.id = 'zenit-ui-enhance';" +
        "      style.textContent = " +
        "        '*{scrollbar-width:thin;scrollbar-color:rgba(120,120,128,.45) transparent;}' +" +
        "        '*::-webkit-scrollbar{width:8px;height:8px;}' +" +
        "        '*::-webkit-scrollbar-track{background:transparent;}' +" +
        "        '*::-webkit-scrollbar-thumb{background:rgba(120,120,128,.45);border-radius:999px;border:2px solid transparent;background-clip:padding-box;}' +" +
        "        '*::-webkit-scrollbar-thumb:hover{background:rgba(120,120,128,.7);border:2px solid transparent;background-clip:padding-box;}' +" +
        "        '*::-webkit-scrollbar-corner{background:transparent;}';" +
        "      var root = document.documentElement || document.head || document.body;" +
        "      if (root) root.appendChild(style);" +
        "      else document.addEventListener('DOMContentLoaded', inject, {once:true});" +
        "    } catch (_) {}" +
        "  }" +
        "  inject();" +
        "})();";

    /// <summary>Sağ tıkı engelleyen sitelerde de menünün açılabilmesi için sayfaya enjekte edilen betik.</summary>
    private const string ContextMenuScript =
        "(function () {" +
        "  if (window.__zenitContextMenuHooked) { return; }" +
        "  window.__zenitContextMenuHooked = true;" +
        "  function mediaAt(x,y){" +
        "    var el = document.elementFromPoint(x,y);" +
        "    while(el){" +
        "      if(el.tagName==='IMG' && el.currentSrc) return {url:el.currentSrc, kind:'image'};" +
        "      if(el.tagName==='VIDEO'){ var v=el.currentSrc || (el.querySelector('source')||{}).src || ''; if(v) return {url:v, kind:'video'}; }" +
        "      if(el.tagName==='AUDIO'){ var a=el.currentSrc || (el.querySelector('source')||{}).src || ''; if(a) return {url:a, kind:'audio'}; }" +
        "      var bg = getComputedStyle(el).backgroundImage||'';" +
        "      var m = bg.match(/url\\([\"']?(.*?)[\"']?\\)/);" +
        "      if(m && m[1] && m[1].indexOf('data:')!==0) return {url:new URL(m[1], location.href).href, kind:'image'};" +
        "      el = el.parentElement;" +
        "    }" +
        "    return null;" +
        "  }" +
        "  document.addEventListener('contextmenu', function (e) {" +
        "    var x = e.clientX, y = e.clientY;" +
        "    var media = mediaAt(x,y);" +
        "    setTimeout(function () {" +
        "      if (!e.defaultPrevented) { return; }" +
        "      var el = document.activeElement;" +
        "      var editable = !!(el && (el.tagName === 'INPUT' || el.tagName === 'TEXTAREA' || el.isContentEditable));" +
        "      var sel = String(window.getSelection ? window.getSelection() : '');" +
        "      try {" +
        "        window.chrome.webview.postMessage({ zenitContextMenu: true, x: x, y: y, selection: sel, editable: editable, mediaUrl: media?media.url:'', mediaKind: media?media.kind:'' });" +
        "      } catch (_) {}" +
        "    }, 0);" +
        "  }, true);" +
        "})();";

    private void OnWebMessage(WebView2 webView, CoreWebView2WebMessageReceivedEventArgs args)
    {
        try
        {
            using var doc = JsonDocument.Parse(args.WebMessageAsJson);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                return;
            }

            if (root.TryGetProperty("zenitContextMenu", out _))
            {
                var x = root.TryGetProperty("x", out var xEl) ? xEl.GetDouble() : 0;
                var y = root.TryGetProperty("y", out var yEl) ? yEl.GetDouble() : 0;
                var selection = root.TryGetProperty("selection", out var selEl) ? selEl.GetString() ?? string.Empty : string.Empty;
                var editable = root.TryGetProperty("editable", out var edEl) && edEl.GetBoolean();
                var mediaUrl = root.TryGetProperty("mediaUrl", out var mu) ? mu.GetString() ?? string.Empty : string.Empty;
                var mediaKind = root.TryGetProperty("mediaKind", out var mk) ? mk.GetString() ?? string.Empty : string.Empty;

                ShowFallbackContextMenu(webView, x, y, selection, editable, mediaUrl, mediaKind);
                return;
            }

            if (root.TryGetProperty("type", out var typeEl))
            {
                var type = typeEl.GetString() ?? string.Empty;
                switch (type)
                {
                    case "openDownloadsFolder":
                        OpenFolderInExplorer(GetDownloadsFolder());
                        break;
                    case "clearDownloads":
                        DownloadStore.Clear();
                        if (_internalUrls.TryGetValue(webView, out var durl) && InternalPageName(durl) == "downloads") NavigateInternal(webView, "zenit://downloads");
                        break;
                    case "openProfileFolder":
                        OpenFolderInExplorer(WebViewEnvironment.UserDataFolder);
                        break;
                    case "openUrl":
                        var url = root.TryGetProperty("url", out var u) ? u.GetString() ?? string.Empty : string.Empty;
                        if (!string.IsNullOrWhiteSpace(url)) NavigateTo(url);
                        break;
                    case "saveSettings":
                        if (root.TryGetProperty("homeUrl", out var h)) AppSettings.Current.HomeUrl = h.GetString() ?? AppSettings.Current.HomeUrl;
                        if (root.TryGetProperty("checkUpdates", out var c)) AppSettings.Current.CheckUpdatesOnStartup = c.GetBoolean();
                        if (root.TryGetProperty("extensions", out var exts) && exts.ValueKind == JsonValueKind.Object)
                        {
                            foreach (var prop in exts.EnumerateObject())
                            {
                                if (prop.Value.ValueKind == JsonValueKind.True || prop.Value.ValueKind == JsonValueKind.False)
                                    AppSettings.Current.Extensions[prop.Name] = prop.Value.GetBoolean();
                            }
                        }
                        AppSettings.Save();
                        break;
                }
            }
        }
        catch
        {
            // Site kendi mesajlarını gönderiyor olabilir
        }
    }

    /// <summary>Sayfa kendi sağ tık menüsünü engellediğinde Zenit menüsünü gösterir.</summary>
    private void ShowFallbackContextMenu(WebView2 view, double x, double y, string selection, bool editable, string mediaUrl = "", string mediaKind = "")
    {
        var flyout = new MenuFlyout();
        var hasContextAction = false;

        if (!string.IsNullOrWhiteSpace(mediaUrl))
        {
            var (openLabel, downloadLabel) = mediaKind switch
            {
                "video" => ("Videoyu aç", "Videoyu indir"),
                "audio" => ("Sesi aç", "Sesi indir"),
                _ => ("Resmi aç", "Resmi indir"),
            };
            flyout.Items.Add(CreateItem(openLabel, Symbol.OpenFile, () => OpenUrl(view, mediaUrl)));
            flyout.Items.Add(CreateItem("Yeni sekmede aç", Symbol.NewWindow, () => AddTab(mediaUrl)));
            flyout.Items.Add(CreateItem(downloadLabel, Symbol.Download, () => DownloadMediaAsync(view, mediaUrl)));
            flyout.Items.Add(CreateItem("Medya adresini kopyala", Symbol.Copy, () => CopyText(mediaUrl)));
            hasContextAction = true;
        }

        if (!string.IsNullOrEmpty(selection))
        {
            if (hasContextAction) flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Kopyala", Symbol.Copy, () => CopyText(selection)));
            flyout.Items.Add(CreateItem("Seçimi \"Google\"da ara", Symbol.Find,
                () => OpenUrl(view, "https://www.google.com/search?q=" + Uri.EscapeDataString(selection))));
            hasContextAction = true;
        }

        if (editable)
        {
            if (hasContextAction) flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Yapıştır", Symbol.Paste, () => PasteTextAsync(view)));
            flyout.Items.Add(CreateItem("Tümünü seç", Symbol.SelectAll, () => SelectAllAsync(view)));
            hasContextAction = true;
        }

        if (hasContextAction) flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Sayfa adresini kopyala", Symbol.Copy, () => CopyText(GetCurrentUrl())));
        flyout.Items.Add(CreateItem("Yazdır", Symbol.Print, () => PrintPageAsync(view)));

        try
        {
            flyout.ShowAt(view, new FlyoutShowOptions
            {
                Position = new Point(x, y),
                ShowMode = FlyoutShowMode.Standard,
            });
        }
        catch
        {
            // Menü açılamadı
        }
    }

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

        SaveSession();
    }

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        UpdateTabVisibilityAndSuspension();

        _isLoading = false;
        SyncBrowserState();
        UpdateWindowTitle();
        SaveSession();
    }

    /// <summary>
    /// Aktif sekmeyi gösteririr; arka plandaki sekmeleri düşük bellek hedefine
    /// alıp askıya alır (bellek ve CPU kullanımı belirgin düşer).
    /// </summary>
    private async void UpdateTabVisibilityAndSuspension()
    {
        var active = ActiveView;
        foreach (var child in WebViewHost.Children)
        {
            if (child is not WebView2 view)
            {
                continue;
            }

            view.Visibility = view == active ? Visibility.Visible : Visibility.Collapsed;

            var core = view.CoreWebView2;
            if (core is null)
            {
                continue;
            }

            try
            {
                if (view == active)
                {
                    core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
                    core.Resume();
                }
                else
                {
                    core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                    await core.TrySuspendAsync();
                }
            }
            catch
            {
                // Askıya alınamadı (indirme, iletişim kutusu vb. açık olabilir)
            }
        }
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

    private void FocusAddressAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        AddressBar.Focus(FocusState.Programmatic);
    }

    private void ReloadAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        ActiveView?.Reload();
    }

    // ----- Araç çubuğu -----

    private void BtnGeri_Click(object sender, RoutedEventArgs e) => ActiveView?.GoBack();

    private void BtnIleri_Click(object sender, RoutedEventArgs e) => ActiveView?.GoForward();

    private void BtnYenile_Click(object sender, RoutedEventArgs e) => ActiveView?.Reload();

    private void BtnAnaSayfa_Click(object sender, RoutedEventArgs e) => GoHome();

    private static void OpenFolderInExplorer(string folderPath)
    {
        if (!Directory.Exists(folderPath))
        {
            return;
        }

        var startInfo = new ProcessStartInfo
        {
            FileName = "explorer.exe",
            Arguments = "\"" + folderPath + "\"",
            UseShellExecute = true,
        };

        try
        {
            Process.Start(startInfo);
        }
        catch
        {
            // Explorer açılamadı
        }
    }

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
        // Düzenlerken sola hizala, tam URL'yi göster ve seç
        AddressBar.TextAlignment = TextAlignment.Left;
        AddressBar.HorizontalContentAlignment = HorizontalAlignment.Left;
        AddressBar.Text = GetCurrentUrl();
        ToolTipService.SetToolTip(AddressBar, GetCurrentUrl());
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

        if (IsInternalUrl(text))
        {
            NavigateInternal(view, text);
            view.Focus(FocusState.Programmatic);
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
                _internalUrls.Remove(view);
                view.Source = uri;
            }
        }
        else
        {
            _internalUrls.Remove(view);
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
        if (view is not null && _internalUrls.TryGetValue(view, out var internalUrl))
        {
            return internalUrl;
        }

        return view?.CoreWebView2?.Source ?? view?.Source?.ToString() ?? string.Empty;
    }

    private static bool IsInternalUrl(string? url)
        => !string.IsNullOrWhiteSpace(url) && url.StartsWith("zenit://", StringComparison.OrdinalIgnoreCase);

    private static string InternalPageName(string url)
    {
        if (!IsInternalUrl(url)) return string.Empty;
        var rest = url["zenit://".Length..];
        var q = rest.IndexOfAny(new[] { '?', '#', '/' });
        return (q >= 0 ? rest[..q] : rest).Trim().ToLowerInvariant();
    }

    private void NavigateInternal(WebView2 view, string url)
    {
        var name = InternalPageName(url);
        _internalUrls[view] = "zenit://" + (string.IsNullOrEmpty(name) ? "newtab" : name);
        var html = BuildInternalPageHtml(name);
        view.NavigateToString(html);
        SyncBrowserState();
        UpdateWindowTitle();
    }

    private string BuildInternalPageHtml(string name)
    {
        var title = name switch
        {
            "settings" or "ayarlar" => "Ayarlar",
            "downloads" or "indirilenler" => "İndirilenler",
            "profile" or "profil" => "Profil",
            "extensions" or "uzantilar" or "eklentiler" => "Eklentiler",
            "about" or "hakkinda" => "Hakkında",
            _ => "Yeni Sekme",
        };

        var body = name switch
        {
            "settings" or "ayarlar" => BuildSettingsHtml(),
            "downloads" or "indirilenler" => BuildDownloadsHtml(),
            "profile" or "profil" => BuildProfileHtml(),
            "extensions" or "uzantilar" or "eklentiler" => BuildExtensionsHtml(),
            "about" or "hakkinda" => BuildAboutHtml(),
            _ => BuildNewTabHtml(),
        };

        return $$"""
<!doctype html>
<html lang="tr">
<head>
<meta charset="utf-8">
<meta name="viewport" content="width=device-width,initial-scale=1">
<title>{{System.Net.WebUtility.HtmlEncode(title)}} - Zenit</title>
<style>
:root{--bg:#f6f7f9;--card:#ffffff;--text:#1f2937;--muted:#6b7280;--line:#e6e8ec;--accent:#2b7fff;}
*{box-sizing:border-box}
body{margin:0;font-family:Segoe UI,system-ui,-apple-system,sans-serif;background:var(--bg);color:var(--text);}
.wrap{max-width:920px;margin:28px auto;padding:0 20px;}
h1{font-size:28px;margin:0 0 6px 0;font-weight:650;}
.sub{color:var(--muted);margin:0 0 20px 0;}
.card{background:var(--card);border:1px solid var(--line);border-radius:14px;padding:18px 18px;margin:14px 0;box-shadow:0 1px 2px rgba(0,0,0,.03);}
.card h2{font-size:13px;letter-spacing:.02em;color:var(--muted);margin:0 0 12px 0;text-transform:uppercase;}
.row{display:flex;gap:12px;align-items:center;justify-content:space-between;padding:10px 0;border-top:1px solid #f0f1f3;}
.row:first-of-type{border-top:none;padding-top:0}
.muted{color:var(--muted);font-size:13px;}
.btn{background:#fff;border:1px solid var(--line);color:var(--text);padding:9px 14px;border-radius:10px;cursor:pointer;font-size:13px;}
.btn:hover{background:#f8f9fb}
.btn.primary{background:var(--accent);color:#fff;border-color:var(--accent);}
input[type=text]{width:100%;padding:10px 12px;border:1px solid var(--line);border-radius:10px;font-size:14px;background:#fff;color:var(--text);}
.list{list-style:none;padding:0;margin:0;}
.list li{padding:10px 0;border-top:1px solid #f0f1f3;font-size:13px;word-break:break-all;}
.list li:first-child{border-top:none}
a{color:var(--accent);text-decoration:none}
.small{font-size:12px;color:var(--muted)}
.pill{display:inline-block;padding:4px 10px;border-radius:999px;background:#eef4ff;color:#2457b2;font-size:12px;}
</style>
</head>
<body>
  <div class="wrap">
    <h1>{{System.Net.WebUtility.HtmlEncode(title)}}</h1>
    {{body}}
  </div>
</body>
</html>
""";
    }

    private string BuildSettingsHtml()
    {
        var home = System.Net.WebUtility.HtmlEncode(AppSettings.Current.HomeUrl);
        var check = AppSettings.Current.CheckUpdatesOnStartup ? "checked" : "";
        var extRows = new System.Text.StringBuilder();
        foreach (var ext in ExtensionService.Discover())
        {
            var enabled = ExtensionService.IsEnabled(ext.Id) ? "checked" : "";
            var id = System.Net.WebUtility.HtmlEncode(ext.Id);
            var name = System.Net.WebUtility.HtmlEncode(ext.Name);
            extRows.Append($$"""<div class="row"><div><div>{{name}}</div><div class="muted">{{id}}</div></div><label class="small"><input type="checkbox" data-ext="{{id}}" {{enabled}}> Açık</label></div>""");
        }
        if (extRows.Length == 0) extRows.Append("<div class='muted'>Yüklü eklenti yok.</div>");

        return $$"""
<p class="sub">Zenit'i kendinize göre ayarlayın.</p>
<div class="card">
  <h2>Görünüm ve başlangıç</h2>
  <div class="muted" style="margin-bottom:8px">Ana sayfa adresi</div>
  <input type="text" id="homeUrl" value="{{home}}">
  <div style="margin-top:14px" class="row"><div><div>Başlangıçta güncellemeleri denetle</div><div class="muted">Yeni sürüm çıktığında bildirim gösterilir</div></div><label class="small"><input type="checkbox" id="checkUpdates" {{check}}> Açık</label></div>
  <div style="margin-top:14px"><button class="btn primary" onclick="saveSettings()">Kaydet</button> <span id="saved" class="small"></span></div>
</div>
<div class="card">
  <h2>Eklentiler</h2>
  {{extRows}}
  <p class="muted" style="margin-top:12px">Değişiklikler yeni sekme/yüklemede uygulanır.</p>
</div>
<div class="card">
  <h2>Kısayollar</h2>
  <div class="muted">Ctrl+T yeni sekme · Ctrl+W kapat · Ctrl+L adres çubuğu · Ctrl+R yenile</div>
</div>
<script>
function saveSettings(){
  const homeUrl = document.getElementById('homeUrl').value;
  const checkUpdates = document.getElementById('checkUpdates').checked;
  const exts = {};
  document.querySelectorAll('[data-ext]').forEach(el=>exts[el.getAttribute('data-ext')] = el.checked);
  window.chrome.webview.postMessage({type:'saveSettings', homeUrl, checkUpdates, extensions: exts});
  document.getElementById('saved').textContent = 'Kaydedildi.';
  setTimeout(()=>document.getElementById('saved').textContent='', 1500);
}
</script>
""";
    }

    private string BuildDownloadsHtml()
    {
        var items = GetDownloadPaths().Take(100).ToList();
        var rows = new System.Text.StringBuilder();
        foreach (var item in items)
        {
            var enc = System.Net.WebUtility.HtmlEncode(item);
            rows.Append($"<li>{enc}</li>");
        }
        if (rows.Length == 0) rows.Append("<li class='muted'>Henüz indirme yok. Bir dosya indirdiğinizde burada görünecek.</li>");
        var folder = System.Net.WebUtility.HtmlEncode(GetDownloadsFolder());
        return $$"""
<p class="sub">İndirdiğiniz dosyalar burada listelenir.</p>
<div class="card">
  <h2>Dosyalar</h2>
  <ul class="list">{{rows}}</ul>
  <div style="margin-top:14px">
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openDownloadsFolder'})">Klasörü aç</button>
    <button class="btn" onclick="location.reload()">Yenile</button>
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'clearDownloads'})">Listeyi temizle</button>
  </div>
  <p class="muted" style="margin-top:10px">Klasör: {{folder}}</p>
</div>
""";
    }

    private string BuildProfileHtml()
    {
        var profile = System.Net.WebUtility.HtmlEncode(WebViewEnvironment.UserDataFolder);
        var downloads = System.Net.WebUtility.HtmlEncode(GetDownloadsFolder());
        return $$"""
<p class="sub">Tarayıcı profiliniz ve verileriniz.</p>
<div class="card">
  <h2>Yerel profil</h2>
  <div class="row"><div><div>Profil klasörü</div><div class="muted">{{profile}}</div></div></div>
  <div class="row"><div><div>İndirilenler klasörü</div><div class="muted">{{downloads}}</div></div></div>
  <div style="margin-top:14px">
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openProfileFolder'})">Profil klasörünü aç</button>
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openDownloadsFolder'})">İndirilenler klasörünü aç</button>
  </div>
</div>
<div class="card">
  <h2>Hesap</h2>
  <p class="muted">Google hesabınıza giriş yaptıysanız sitelerde oturumunuz bu profilde saklanır.</p>
  <button class="btn" onclick="window.chrome.webview.postMessage({type:'openUrl', url:'https://myaccount.google.com/'})">Google hesabını yönet</button>
</div>
""";
    }

    private string BuildExtensionsHtml()
    {
        var extRows = new System.Text.StringBuilder();
        foreach (var ext in ExtensionService.Discover())
        {
            var enabled = ExtensionService.IsEnabled(ext.Id) ? "Açık" : "Kapalı";
            var id = System.Net.WebUtility.HtmlEncode(ext.Id);
            var name = System.Net.WebUtility.HtmlEncode(ext.Name);
            extRows.Append($$"""<div class="row"><div><div>{{name}}</div><div class="muted">{{id}}</div></div><span class="pill">{{enabled}}</span></div>""");
        }
        if (extRows.Length == 0) extRows.Append("<div class='muted'>Yüklü eklenti yok.</div>");

        return $$"""
<p class="sub">Tarayıcınızı eklentilerle güçlendirin.</p>
<div class="card">
  <h2>Yüklü eklentiler</h2>
  {{extRows}}
  <div style="margin-top:14px">
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openUrl', url:'zenit://settings'})">Ayarlar'dan yönet</button>
  </div>
  <p class="muted" style="margin-top:10px">Eklentiler Ayarlar sayfasından açılıp kapatılabilir.</p>
</div>
""";
    }

    private string BuildAboutHtml()
    {
        var ver = System.Net.WebUtility.HtmlEncode(UpdateService.CurrentVersion.ToString(3));
        return $$"""
<p class="sub">Hızlı, sade ve modern masaüstü tarayıcı.</p>
<div class="card">
  <h2>Zenit</h2>
  <p><span class="pill">Sürüm v{{ver}}</span></p>
  <p class="muted">Chromium (WebView2) tabanlı. Sekmeler, yerleşik eklentiler, indirmeler ve modern arayüz.</p>
  <p><a href="#" onclick="window.chrome.webview.postMessage({type:'openUrl', url:'https://github.com/Lionapp1/Zenit'}); return false;">github.com/Lionapp1/Zenit</a></p>
</div>
""";
    }

    private string BuildNewTabHtml()
    {
        return """
<p class="sub">Hızlı ve sade gezinme.</p>
<div class="card">
  <h2>Başlangıç</h2>
  <p class="muted">Adres çubuğuna bir URL yazın veya arama yapın.</p>
  <div style="display:flex;gap:8px;flex-wrap:wrap;margin-top:10px">
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openUrl', url:'https://www.google.com'})">Google</button>
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openUrl', url:'https://www.youtube.com'})">YouTube</button>
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openUrl', url:'https://www.instagram.com'})">Instagram</button>
    <button class="btn" onclick="window.chrome.webview.postMessage({type:'openUrl', url:'https://x.com'})">X</button>
  </div>
</div>
""";
    }

    /// <summary>Adres çubuğunu ve gezinme butonlarını aktif sekmeye göre eşitler.</summary>
    private void SyncBrowserState()
    {
        var view = ActiveView;

        if (AddressBar.FocusState == FocusState.Unfocused)
        {
            var fullUrl = GetCurrentUrl();
            AddressBar.Text = FormatUrlForDisplay(fullUrl);
            AddressBar.TextAlignment = TextAlignment.Center;
            AddressBar.HorizontalContentAlignment = HorizontalAlignment.Center;
            ToolTipService.SetToolTip(AddressBar, fullUrl);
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

        if (IsInternalUrl(url))
        {
            return url;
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
            await ShowMessageAsync("Uygulama Olarak Yükle", "Bu sayfa yüklenemiyor veya geçerli bir adres değil.");
            return;
        }

        var defaultName = ActiveView?.CoreWebView2?.DocumentTitle;
        if (string.IsNullOrWhiteSpace(defaultName))
        {
            defaultName = uri.Host;
        }

        var nameBox = new TextBox { Header = "Uygulama adı", Text = defaultName, PlaceholderText = "Örn. Instagram" };
        var desktopToggle = new ToggleSwitch { Header = "Masaüstüne kısayol ekle", IsOn = true, OnContent = "Açık", OffContent = "Kapalı" };
        var startToggle = new ToggleSwitch { Header = "Başlat menüsüne ekle", IsOn = true, OnContent = "Açık", OffContent = "Kapalı" };

        var panel = new StackPanel { Spacing = 8, MinWidth = 380 };
        panel.Children.Add(new TextBlock
        {
            Text = "Bu siteyi ayrı bir uygulama gibi kullanın",
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Zenit, siteyi araç çubuksuz kendi penceresinde açar. Sosyal medya ve sık kullandığınız siteler için idealdir.",
            Style = CaptionStyle,
            TextWrapping = TextWrapping.Wrap,
            Margin = new Thickness(0, 0, 0, 4),
        });
        panel.Children.Add(new TextBlock { Text = "Site", Style = SectionStyle });
        panel.Children.Add(new TextBlock { Text = uri.Host, FontSize = 14, Opacity = 0.9 });
        panel.Children.Add(new TextBlock { Text = FormatUrlForDisplay(uri.ToString()), Style = CaptionStyle, TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(nameBox);
        panel.Children.Add(desktopToggle);
        panel.Children.Add(startToggle);

        var dialog = new ContentDialog
        {
            Title = "Uygulama olarak yükle",
            Content = new ScrollViewer { Content = panel, MaxHeight = 440 },
            PrimaryButtonText = "Yükle",
            CloseButtonText = "Vazgeç",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        var result = await dialog.ShowAsync();
        if (result != ContentDialogResult.Primary)
        {
            return;
        }

        if (!desktopToggle.IsOn && !startToggle.IsOn)
        {
            await ShowMessageAsync("Uygulama Olarak Yükle", "En az bir konum seçin (Masaüstü veya Başlat menüsü).");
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

        await ShowMessageAsync("Uygulama yüklendi",
            $"\"{name}\" hazır.\n\nKonum: {string.Join(", ", created)}\n\nKısayoldan açıldığında site kendi penceresinde, araç çubuksuz açılır.");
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

    private void MenuSettings_Click(object sender, RoutedEventArgs e) => NavigateTo("zenit://settings");
    private void MenuExtensions_Click(object sender, RoutedEventArgs e) => NavigateTo("zenit://extensions");

    private void MenuDownloads_Click(object sender, RoutedEventArgs e) => NavigateTo("zenit://downloads");

    private void MenuProfile_Click(object sender, RoutedEventArgs e) => NavigateTo("zenit://profile");

    /// <summary>İndirilenler: kaydedilen + Downloads klasöründeki dosyaları listeler ve klasörü açma seçeneği sunar.</summary>
    private async Task ShowDownloadsDialogAsync()
    {
        var panel = new StackPanel { Spacing = 4, MinWidth = 360 };
        var items = GetDownloadPaths();
        panel.Children.Add(new TextBlock
        {
            Text = items.Count == 0
                ? "Henüz indirme yok. Bir dosya indirdiğinizde burada görünecek."
                : $"Toplam {items.Count} öğe",
            Style = CaptionStyle,
            TextWrapping = TextWrapping.Wrap,
        });

        var list = new ListView
        {
            ItemsSource = items,
            Height = 300,
            SelectionMode = ListViewSelectionMode.Single,
        };
        panel.Children.Add(list);

        var openFileButton = new Button { Content = "Seçili dosyayı aç", Margin = new Thickness(0, 8, 0, 0) };
        openFileButton.Click += (s, e) =>
        {
            if (list.SelectedItem is not string selected) return;
            var path = selected.Contains("  —  ") ? selected[(selected.LastIndexOf("  —  ") + 5)..] : selected;
            try
            {
                if (File.Exists(path))
                {
                    Process.Start(new ProcessStartInfo { FileName = path, UseShellExecute = true });
                }
                else
                {
                    OpenFolderInExplorer(GetDownloadsFolder());
                }
            }
            catch { }
        };
        panel.Children.Add(openFileButton);

        var openButton = new Button { Content = "İndirilenler klasörünü aç", Margin = new Thickness(0, 4, 0, 0) };
        openButton.Click += (s, e) => OpenFolderInExplorer(GetDownloadsFolder());
        panel.Children.Add(openButton);

        var refreshButton = new Button { Content = "Yenile", Margin = new Thickness(0, 4, 0, 0) };
        refreshButton.Click += (s, e) => RefreshDownloadsList(list);
        panel.Children.Add(refreshButton);

        var dialog = new ContentDialog
        {
            Title = "İndirilenler",
            Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
            CloseButtonText = "Kapat",
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }
    }

    /// <summary>İndirilenlerin güncel listesini listeye atar.</summary>
    private void RefreshDownloadsList(ListView list)
    {
        list.ItemsSource = new List<string>(GetDownloadPaths());
    }

    /// <summary>Tüm bilinen indirilen dosya yolları (DownloadStore + Downloads klasörü).</summary>
    private static List<string> GetDownloadPaths()
    {
        var files = new List<string>();

        foreach (var path in DownloadStore.GetPaths())
        {
            if (!string.IsNullOrWhiteSpace(path) && !files.Contains(path))
            {
                files.Add(path);
            }
        }

        var downloadsDir = GetDownloadsFolder();
        if (Directory.Exists(downloadsDir))
        {
            try
            {
                var dirFiles = new List<string>(Directory.GetFiles(downloadsDir));
                dirFiles.Sort((a, b) => File.GetLastWriteTimeUtc(b).CompareTo(File.GetLastWriteTimeUtc(a)));
                foreach (var file in dirFiles)
                {
                    if (!files.Contains(file))
                    {
                        files.Add(file);
                    }
                }
            }
            catch { }
        }

        // Görüntü için durum etiketi ekle
        var display = new List<string>();
        foreach (var path in files)
        {
            var name = Path.GetFileName(path);
            if (string.IsNullOrWhiteSpace(name)) name = path;
            var status = "";
            if (path.EndsWith(".crdownload", StringComparison.OrdinalIgnoreCase))
            {
                status = " (İndiriliyor...)";
            }
            else if (!File.Exists(path))
            {
                status = " (Bulunamadı)";
            }
            display.Add(name + status + "  —  " + path);
        }

        return display;
    }

    private static string GetDownloadsFolder()
    {
        return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }

    /// <summary>Profil: aktif tarayıcı profilini ve verilerini gösterir.</summary>
    private async Task ShowProfileDialogAsync()
    {
        var panel = new StackPanel { Spacing = 8, MinWidth = 380 };

        panel.Children.Add(new TextBlock
        {
            Text = "Yerel Profil",
            FontSize = 20,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Bu profilde oturum açtığınız siteler (Google, Instagram, X vb.), çerezler ve geçmiş bu cihazda saklanır.",
            Style = CaptionStyle,
            TextWrapping = TextWrapping.Wrap,
        });

        panel.Children.Add(new TextBlock { Text = "Profil klasörü", Style = SectionStyle, Margin = new Thickness(0, 8, 0, 0) });
        panel.Children.Add(new TextBlock
        {
            Text = WebViewEnvironment.UserDataFolder,
            Style = CaptionStyle,
            TextWrapping = TextWrapping.Wrap,
        });

        panel.Children.Add(new TextBlock { Text = "İndirilenler klasörü", Style = SectionStyle, Margin = new Thickness(0, 8, 0, 0) });
        panel.Children.Add(new TextBlock
        {
            Text = GetDownloadsFolder(),
            Style = CaptionStyle,
            TextWrapping = TextWrapping.Wrap,
        });

        // Profil klasöründeki üst düzey içerik
        var profileEntries = new List<string>();
        if (Directory.Exists(WebViewEnvironment.UserDataFolder))
        {
            try
            {
                foreach (var entry in Directory.GetFileSystemEntries(WebViewEnvironment.UserDataFolder))
                {
                    profileEntries.Add(Path.GetFileName(entry));
                }
            }
            catch { }
        }

        if (profileEntries.Count > 0)
        {
            panel.Children.Add(new TextBlock { Text = "Profil verileri", Style = SectionStyle, Margin = new Thickness(0, 8, 0, 0) });
            panel.Children.Add(new ListView
            {
                ItemsSource = profileEntries,
                Height = 140,
                SelectionMode = ListViewSelectionMode.None,
            });
        }

        var openProfile = new Button { Content = "Profil klasörünü aç", Margin = new Thickness(0, 8, 0, 0) };
        openProfile.Click += (s, e) => OpenFolderInExplorer(WebViewEnvironment.UserDataFolder);
        panel.Children.Add(openProfile);

        var openDownloads = new Button { Content = "İndirilenler klasörünü aç", Margin = new Thickness(0, 4, 0, 0) };
        openDownloads.Click += (s, e) => OpenFolderInExplorer(GetDownloadsFolder());
        panel.Children.Add(openDownloads);

        var openAccounts = new Button { Content = "Google hesabını yönet", Margin = new Thickness(0, 4, 0, 0) };
        openAccounts.Click += (s, e) => { AddTab("https://myaccount.google.com/"); };
        panel.Children.Add(openAccounts);

        var dialog = new ContentDialog
        {
            Title = "Profil",
            Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
            CloseButtonText = "Kapat",
            XamlRoot = XamlRoot,
        };

        await dialog.ShowAsync();
    }

    private async Task ShowSettingsDialogAsync()
    {
        var homeBox = new TextBox
        {
            Header = "Ana sayfa adresi",
            Text = AppSettings.Current.HomeUrl,
            PlaceholderText = "https://www.google.com",
        };
        var updateToggle = new ToggleSwitch
        {
            Header = "Açılışta güncellemeleri denetle",
            IsOn = AppSettings.Current.CheckUpdatesOnStartup,
            OnContent = "Açık",
            OffContent = "Kapalı",
        };

        var panel = new StackPanel { Spacing = 4, MinWidth = 360 };
        panel.Children.Add(new TextBlock { Text = "GÖZATMA", Style = SectionStyle });
        panel.Children.Add(homeBox);
        panel.Children.Add(new TextBlock { Text = "GÜNCELLEMELER", Style = SectionStyle, Margin = new Thickness(0, 16, 0, 4) });
        panel.Children.Add(updateToggle);
        panel.Children.Add(new TextBlock
        {
            Text = "Yeni sürümler GitHub üzerinden indirilir; kurulumdan sonra Zenit yeniden başlar.",
            Style = CaptionStyle,
        });

        var extensionToggles = new List<(string Id, ToggleSwitch Toggle)>();
        var extensions = ExtensionService.Discover();
        if (extensions.Count > 0)
        {
            panel.Children.Add(new TextBlock { Text = "EKLENTİLER", Style = SectionStyle, Margin = new Thickness(0, 16, 0, 4) });
            foreach (var extension in extensions)
            {
                var toggle = new ToggleSwitch
                {
                    Header = extension.Name,
                    IsOn = ExtensionService.IsEnabled(extension.Id),
                    OnContent = "Açık",
                    OffContent = "Kapalı",
                };
                extensionToggles.Add((extension.Id, toggle));
                panel.Children.Add(toggle);
            }

            panel.Children.Add(new TextBlock
            {
                Text = "Değişiklikler sayfa yenilendikten veya yeni sekme açıldıktan sonra uygulanır.",
                Style = CaptionStyle,
            });
        }

        panel.Children.Add(new TextBlock
        {
            Text = $"Zenit v{UpdateService.CurrentVersion.ToString(3)}",
            Style = CaptionStyle,
            Margin = new Thickness(0, 16, 0, 0),
        });

        var dialog = new ContentDialog
        {
            Title = "Ayarlar",
            Content = new ScrollViewer { Content = panel, MaxHeight = 460 },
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
        foreach (var (id, toggle) in extensionToggles)
        {
            AppSettings.Current.Extensions[id] = toggle.IsOn;
        }

        AppSettings.Save();
    }

    private static Style SectionStyle => (Style)Application.Current.Resources["ZenitSectionHeaderStyle"];

    private static Style CaptionStyle => (Style)Application.Current.Resources["ZenitCaptionStyle"];

    private static Style TitleStyle => (Style)Application.Current.Resources["ZenitTitleStyle"];

    private static Style SubtitleStyle => (Style)Application.Current.Resources["ZenitSubtitleStyle"];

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

    private void MenuAbout_Click(object sender, RoutedEventArgs e) => NavigateTo("zenit://about");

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
        var infoPanel = new StackPanel { Spacing = 6 };
        infoPanel.Children.Add(new TextBlock
        {
            Text = $"Zenit {info.Tag} hazır",
            Style = SubtitleStyle,
        });
        infoPanel.Children.Add(new TextBlock
        {
            Text = $"Şu anki sürüm: v{UpdateService.CurrentVersion.ToString(3)}",
            Style = CaptionStyle,
        });
        infoPanel.Children.Add(new TextBlock
        {
            Text = "Güncelleme indirilip kurulacak; ardından Zenit otomatik olarak yeniden açılacak.",
            Style = CaptionStyle,
            Margin = new Thickness(0, 8, 0, 0),
        });

        var dialog = new ContentDialog
        {
            Title = "Güncelleme hazır",
            Content = infoPanel,
            PrimaryButtonText = "Güncelle ve Yeniden Başlat",
            CloseButtonText = "Daha Sonra",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        var progressPanel = new StackPanel { Spacing = 10 };
        progressPanel.Children.Add(new ProgressBar { IsIndeterminate = true });
        progressPanel.Children.Add(new TextBlock
        {
            Text = "İndirme bitince Zenit kapanıp yeniden açılacak.",
            Style = CaptionStyle,
        });

        var progressDialog = new ContentDialog
        {
            Title = "Güncelleme indiriliyor",
            Content = progressPanel,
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
        var hasContextAction = false;

        // Bağlantı
        if (target.HasLinkUri)
        {
            var link = target.LinkUri;
            flyout.Items.Add(CreateItem("Bağlantıyı aç", Symbol.Link, () => OpenUrl(view, link)));
            flyout.Items.Add(CreateItem("Yeni sekmede aç", Symbol.NewWindow, () => AddTab(link)));
            flyout.Items.Add(CreateItem("Bağlantı adresini kopyala", Symbol.Copy, () => CopyText(link)));
            hasContextAction = true;
        }

        // Resim / video / ses
        if (target.HasSourceUri)
        {
            var source = target.SourceUri;
            var (openLabel, copyLabel, downloadLabel) = target.Kind switch
            {
                CoreWebView2ContextMenuTargetKind.Image => ("Resmi aç", "Resim adresini kopyala", "Resmi indir"),
                CoreWebView2ContextMenuTargetKind.Video => ("Videoyu aç", "Video adresini kopyala", "Videoyu indir"),
                CoreWebView2ContextMenuTargetKind.Audio => ("Sesi aç", "Ses adresini kopyala", "Sesi indir"),
                _ => ("Kaynağı aç", "Kaynak adresini kopyala", "Medyayı indir"),
            };

            if (hasContextAction) flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem(openLabel, Symbol.OpenFile, () => OpenUrl(view, source)));
            flyout.Items.Add(CreateItem("Yeni sekmede aç", Symbol.NewWindow, () => AddTab(source)));
            flyout.Items.Add(CreateItem(downloadLabel, Symbol.Download, () => DownloadMediaAsync(view, source)));
            flyout.Items.Add(CreateItem(copyLabel, Symbol.Copy, () => CopyText(source)));
            hasContextAction = true;
        }

        // Seçili metin
        if (target.HasSelection)
        {
            var selection = target.SelectionText;
            if (hasContextAction) flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Kopyala", Symbol.Copy, () => CopyText(selection)));
            flyout.Items.Add(CreateItem("Seçimi \"Google\"da ara", Symbol.Find,
                () => OpenUrl(view, "https://www.google.com/search?q=" + Uri.EscapeDataString(selection))));
            hasContextAction = true;
        }

        // Metin girişi
        if (target.IsEditable)
        {
            if (hasContextAction) flyout.Items.Add(new MenuFlyoutSeparator());
            flyout.Items.Add(CreateItem("Yapıştır", Symbol.Paste, () => PasteTextAsync(view)));
            flyout.Items.Add(CreateItem("Tümünü seç", Symbol.SelectAll, () => SelectAllAsync(view)));
            hasContextAction = true;
        }

        // Sayfa (her zaman, ama sade)
        if (hasContextAction) flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Sayfa adresini kopyala", Symbol.Copy, () => CopyText(GetCurrentUrl())));
        flyout.Items.Add(CreateItem("Yazdır", Symbol.Print, () => PrintPageAsync(view)));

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

    /// <summary>Medya URL'sini indirmeye zorlar (resim/video/ses). Fetch+blob ile çalışır, CORS engelinde doğrudan linke düşer.</summary>
    private async void DownloadMediaAsync(WebView2 view, string url)
    {
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        try
        {
            var literal = System.Text.Json.JsonSerializer.Serialize(url);
            var script = @"
(async function(u){
  function nameFromUrl(x){
    try {
      var p = new URL(x).pathname.split('/').filter(Boolean).pop() || 'indir';
      return p.split('?')[0] || 'indir';
    } catch(e){ return 'indir'; }
  }
  function saveBlob(blob, name){
    var a = document.createElement('a');
    var obj = URL.createObjectURL(blob);
    a.href = obj;
    a.download = name;
    document.body.appendChild(a);
    a.click();
    a.remove();
    setTimeout(function(){ URL.revokeObjectURL(obj); }, 30000);
  }
  try {
    var r = await fetch(u, {credentials: 'include'});
    if(!r.ok) throw new Error('http ' + r.status);
    var b = await r.blob();
    if(!b || b.size === 0) throw new Error('empty');
    var name = nameFromUrl(u);
    // uzantı yoksa mime'dan tahmin et
    if(!/\.[a-z0-9]{2,5}$/i.test(name)){
      var ext = (b.type||'').split('/')[1]||'';
      ext = ext.split(';')[0].replace('jpeg','jpg').replace('quicktime','mov');
      if(ext) name = name + '.' + ext;
    }
    saveBlob(b, name);
    return 'ok';
  } catch(e) {
    try {
      var a = document.createElement('a');
      a.href = u;
      a.download = nameFromUrl(u);
      a.rel = 'noopener';
      document.body.appendChild(a);
      a.click();
      a.remove();
      return 'fallback';
    } catch(e2) {
      window.open(u, '_blank');
      return 'opened';
    }
  }
})(" + literal + @");";
            await view.ExecuteScriptAsync(script);
        }
        catch
        {
            // İndirme tetiklenemedi - son çare: yeni sekmede aç
            try
            {
                if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
                {
                    view.Source = uri;
                }
            }
            catch { }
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

    // ----- Metin yapıştırma / seçme (sağ tık menüsü) -----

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

    private async void SelectAllAsync(WebView2 view)
    {
        try
        {
            await view.ExecuteScriptAsync("document.execCommand('selectAll');");
        }
        catch { }
    }

    private async void PrintPageAsync(WebView2 view)
    {
        try
        {
            await view.ExecuteScriptAsync("window.print();");
        }
        catch { }
    }
}
