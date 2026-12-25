using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Threading.Tasks;
using System.Text.Json;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.ApplicationModel.DataTransfer;
using Windows.Foundation;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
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
    public static MainPage? Current { get; private set; }

    private bool _started;
    private int _suspensionVersion;
    private byte[]? _capturePng;
    private Point _captureStart;
    private Rect _captureSelection;
    private InMemoryRandomAccessStream? _clipboardStream;
    private string? _captureTempPath;
    private int _sessionSavePending;

    public MainPage()
    {
        Current = this;
        InitializeComponent();
        // WebView2 ortamını önceden ısıt (açılış hızlanır)
        _ = WebViewEnvironment.GetAsync();
        Loaded += (s, e) =>
        {
            if (_started)
            {
                return;
            }

            _started = true;
            ApplyAppearance();
            (App.PrimaryWindow as MainWindow)?.ApplyAppearance();
            RestoreSession();
            CheckUpdatesOnStartupAsync();
            _ = RestoreFanPanelAsync();
        };
    }

    private TabEntry? ActiveEntry => (Tabs.SelectedItem as TabViewItem)?.Tag as TabEntry;
    private WebView2? ActiveView => ActiveEntry?.WebView;

    /// <summary>Aktif sekmenin CoreWebView2'si (gizlilik/veri işlemleri için).</summary>
    public CoreWebView2? ActiveCore => ActiveView?.CoreWebView2;

    // ----- Sekmeler -----

    private void AddTab(string url) => AddTab(url, activate: true);

    /// <summary>
    /// Yeni sekme ekler. activate=false ise sekme arka planda eklenir ve
    /// WebView2 ancak ilk kez seçildiğinde başlatılır (açılış hızı/bellek).
    /// </summary>
    private void AddTab(string url, bool activate)
    {
        var webView = new WebView2
        {
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Stretch,
        };
        var host = new Grid();
        host.Children.Add(webView);
        WebViewHost.Children.Add(host);

        var header = new TextBlock
        {
            Text = "Yeni sekme",
            TextTrimming = TextTrimming.CharacterEllipsis,
            FontSize = 12,
            VerticalAlignment = VerticalAlignment.Center,
            MaxWidth = 150,
        };

        var entry = new TabEntry { WebView = webView, HostGrid = host, PendingUrl = url };

        var item = new TabViewItem
        {
            Header = header,
            Tag = entry,
            IsClosable = true,
            IconSource = new FontIconSource { Glyph = "\uE774", FontSize = 12 },
        };
        entry.Tab = item;

        Tabs.TabItems.Add(item);

        if (activate)
        {
            Tabs.SelectedItem = item;
            EnsureTabInitialized(entry);
        }
    }

    /// <summary>WebView2'yi (gerekirse) başlatır; arka plan sekmeleri tembel başlar.</summary>
    private void EnsureTabInitialized(TabEntry entry)
    {
        if (entry.Initialized)
        {
            return;
        }

        entry.Initialized = true;
        var url = entry.PendingUrl ?? AppSettings.Current.HomeUrl;
        entry.PendingUrl = null;
        InitializeTabAsync(entry, entry.Tab, url);
    }

    /// <summary>Görünüm ayarlarını (kompakt yerleşim, kompakt sheet) uygular.</summary>
    public void ApplyAppearance()
    {
        try
        {
            var compact = AppSettings.Current.CompactLayout;
            ToolbarGrid.Margin = compact ? new Thickness(6, 1, 6, 2) : new Thickness(8, 2, 8, 4);
            Tabs.Padding = compact ? new Thickness(4, 2, 0, 0) : new Thickness(6, 4, 0, 0);
            AddressBar.Height = compact ? 32 : 34;
            AddressBar.CornerRadius = new CornerRadius(compact ? 16 : 17);
            if (InternalOverlay.Visibility == Visibility.Visible)
            {
                SizeInternalSheet();
            }
        }
        catch
        {
            // Denetimler henüz hazır değil
        }
    }

    /// <summary>Verilen adresi yeni sekmede açar ve açık iç sayfa penceresini kapatır.</summary>
    public void OpenInNewTab(string url)
    {
        CloseInternalSheet();
        AddTab(url);
    }

    /// <summary>Bir eklentiyi açık tüm sekmelerde kapatır (kaldırma öncesi temizlik).</summary>
    public async Task DisableExtensionAsync(string id)
    {
        var json = JsonSerializer.Serialize(id);
        foreach (var obj in Tabs.TabItems)
        {
            if (obj is not TabViewItem item || item.Tag is not TabEntry entry)
            {
                continue;
            }

            var core = entry.WebView.CoreWebView2;
            if (core is null)
            {
                continue;
            }

            try
            {
                await core.ExecuteScriptAsync("window.__zenit && window.__zenit.disable(" + json + ");");
            }
            catch
            {
                // Sayfa hazır değil
            }
        }
    }

    // ----- Gizlilik -----

    /// <summary>Gizlilik ayarları değişince açık sekmelere uygular.</summary>
    public void ApplyPrivacySettings()
    {
        foreach (var obj in Tabs.TabItems)
        {
            if (obj is not TabViewItem item || item.Tag is not TabEntry entry)
            {
                continue;
            }

            try
            {
                if (entry.WebView.CoreWebView2 is { } core)
                {
                    PrivacyService.ApplySettings(core);
                }
            }
            catch
            {
                // Ayar uygulanamadı
            }
        }
    }

    /// <summary>
    /// Eklenti durumları değiştiğinde açık sayfalara hemen uygular:
    /// kapatılan eklenti temizlenir, açılan eklenti çalıştırılır.
    /// </summary>
    public async void ApplyExtensionStates()
    {
        var extensions = ExtensionService.Discover();
        foreach (var obj in Tabs.TabItems)
        {
            if (obj is not TabViewItem item || item.Tag is not TabEntry entry)
            {
                continue;
            }

            var core = entry.WebView.CoreWebView2;
            if (core is null)
            {
                continue;
            }

            foreach (var ext in extensions)
            {
                try
                {
                    if (ExtensionService.IsEnabled(ext.Id))
                    {
                        await core.ExecuteScriptAsync(ExtensionService.Wrap(ext));
                    }
                    else
                    {
                        var id = JsonSerializer.Serialize(ext.Id);
                        await core.ExecuteScriptAsync("window.__zenit && window.__zenit.disable(" + id + ");");
                    }
                }
                catch
                {
                    // Sayfa hazır değil
                }
            }
        }
    }

    private async void InitializeTabAsync(TabEntry entry, TabViewItem item, string url)
    {
        var webView = entry.WebView;
        try
        {
            await webView.EnsureCoreWebView2Async(await WebViewEnvironment.GetAsync());
            if (!WebViewHost.Children.Contains(entry.HostGrid))
            {
                return; // sekme bu sırada kapatılmış
            }

            try
            {
                // Belge betikleri (arayuz/eklentiler/sag tik) kaydedilmeden sayfayi baslatma
                await AttachCoreEvents(entry);
            }
            catch
            {
                // Betik kaydi basarisiz olsa da sayfa acilmaya devam etsin
            }

            if (!WebViewHost.Children.Contains(entry.HostGrid))
            {
                return; // sekme bu sirada kapatilmis
            }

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

    private const string PasswordManagerScript = """
(() => {
  if (window.top !== window) return;
  if (window.__zenitPw) return;
  window.__zenitPw = true;

  function findUserField(form) {
    var fields = form.querySelectorAll('input');
    var best = null;
    for (var i = 0; i < fields.length; i++) {
      var f = fields[i];
      var t = (f.type || '').toLowerCase();
      var name = ((f.name || '') + ' ' + (f.id || '') + ' ' + (f.autocomplete || '') + ' ' + (f.placeholder || '')).toLowerCase();
      if (t === 'hidden' || t === 'password' || t === 'submit' || t === 'button' || t === 'checkbox' || t === 'radio') continue;
      if (t === 'email' || name.indexOf('user') >= 0 || name.indexOf('login') >= 0 || name.indexOf('email') >= 0 || name.indexOf('eposta') >= 0 || name.indexOf('e-posta') >= 0) {
        best = f; break;
      }
      if ((t === 'text' || t === 'tel' || t === '') && !best) best = f;
    }
    return best;
  }

  function findPassField(form) {
    return form.querySelector('input[type="password"]');
  }

  function capture(form) {
    try {
      var root = form || document;
      var pass = findPassField(root);
      if (!pass || !pass.value) return;
      var user = findUserField(form || pass.form || document);
      var username = user ? (user.value || '').trim() : '';
      if (!username && !pass.value) return;
      var origin = location.origin;
      if (!origin || origin === 'null') return;
      window.chrome.webview.postMessage({ zenitPasswordCapture: true, origin: origin, username: username, password: pass.value });
    } catch (e) {}
  }

  document.addEventListener('submit', function (e) {
    try { capture(e.target); } catch (err) {}
  }, true);

  document.addEventListener('click', function (e) {
    try {
      var t = e.target;
      if (!t || !t.closest) return;
      var btn = t.closest('button,input[type="submit"],input[type="button"],[role="button"]');
      if (!btn) return;
      var form = btn.form || btn.closest('form');
      if (form && form.querySelector('input[type="password"]')) capture(form);
    } catch (err) {}
  }, true);

  window.__zenitFillPassword = function (username, password) {
    try {
      var pass = document.querySelector('input[type="password"]');
      if (!pass) return false;
      var form = pass.form || document;
      var user = findUserField(form);
      function setVal(el, val) {
        if (!el || val == null) return;
        var proto = window.HTMLInputElement && window.HTMLInputElement.prototype;
        var setter = proto ? Object.getOwnPropertyDescriptor(proto, 'value') : null;
        if (setter && setter.set) setter.set.call(el, val); else el.value = val;
        el.dispatchEvent(new Event('input', { bubbles: true }));
        el.dispatchEvent(new Event('change', { bubbles: true }));
      }
      if (user && username) setVal(user, username);
      if (password) setVal(pass, password);
      return true;
    } catch (e) { return false; }
  };
})();
""";

    /// <summary>
    /// Her belgeye enjekte edilecek betikleri tek pakette birleştirir:
    /// tek IPC çağrısı (arayüz, eklenti runtime, eklentiler, sağ tık).
    /// </summary>
    private static string BuildDocumentScript()
    {
        var sb = new System.Text.StringBuilder();
        sb.Append(UiEnhanceScript).Append("\n;\n");
        var privacy = PrivacyService.BuildPrivacyScript();
        if (!string.IsNullOrEmpty(privacy))
        {
            sb.Append(privacy).Append("\n;\n");
        }
        sb.Append(ExtensionService.RuntimeScript).Append("\n;\n");
        foreach (var extensionScript in ExtensionService.GetEnabledScripts())
        {
            sb.Append(extensionScript).Append("\n;\n");
        }
        sb.Append(ContextMenuScript).Append("\n;\n");
        sb.Append(PasswordManagerScript);
        return sb.ToString();
    }

    /// <summary>
    /// Bir WebView'in tüm olaylarını ve tarayıcı ayarlarını tek yerden bağlar
    /// (hem ilk sekme hem sonradan başlatılan sekmeler aynı yolu kullanır).
    /// </summary>
    private Task AttachCoreEvents(TabEntry entry)
    {
        if (entry.EventsAttached)
        {
            return entry.ScriptsReady ?? Task.CompletedTask;
        }

        entry.EventsAttached = true;

        var webView = entry.WebView;
        var item = entry.Tab;
        var core = webView.CoreWebView2;

        ApplyBrowserIdentity(core);
        try
        {
            // Uyumluluk: durum çubuğu yok, şifre/otomatik doldurma açık, yakınlaştırma destekli,
            // indirme itibar denetimi engellemesin (modern siteler sorunsuz açılır).
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsBuiltInErrorPageEnabled = false;
            core.Settings.IsReputationCheckingRequired = false;
            core.Settings.IsZoomControlEnabled = true;
            core.Settings.IsPinchZoomEnabled = true;
            core.Settings.IsSwipeNavigationEnabled = false;
        }
        catch
        {
            // Eski WebView2 sürümlerinde bazı ayarlar bulunmayabilir
        }
        // Her sayfa beyaz zemin + açık renk şemasıyla açılsın (siyah flaş olmasın)
        webView.DefaultBackgroundColor = Microsoft.UI.Colors.White;
        try
        {
            core.Profile.PreferredColorScheme = CoreWebView2PreferredColorScheme.Light;
        }
        catch
        {
            // Eski WebView2 sürümünde olmayabilir
        }
        PrivacyService.Apply(core);

        core.WebMessageReceived += (s, e) => OnWebMessage(webView, e);
        core.SourceChanged += (s, e) =>
        {
            if (IsActive(webView))
            {
                SyncBrowserState();
            }
        };
        core.NavigationStarting += (s, e) =>
        {
            entry.IsLoading = true;
            entry.NavigatingUrl = e.Uri;
            entry.FailedUrl = null;
            entry.FailureStatus = CoreWebView2WebErrorStatus.Unknown;
            if (IsActive(webView))
            {
                SyncBrowserState();
            }
        };
        try
        {
            entry.IsPlayingAudio = core.IsDocumentPlayingAudio;
            core.IsDocumentPlayingAudioChanged += (s, e) =>
            {
                try
                {
                    entry.IsPlayingAudio = core.IsDocumentPlayingAudio;
                    // Ses durduysa veya başladıysa askıya alma kararını tazele
                    UpdateTabVisibilityAndSuspension();
                }
                catch { }
            };
        }
        catch { }

        core.NavigationCompleted += (s, e) =>
        {
            entry.IsLoading = false;

            if (e.IsSuccess)
            {
                entry.FailedUrl = null;
                RecordHistory(core);
                _ = TryAutofillPasswordAsync(entry, core);
            }
            else if (e.WebErrorStatus != CoreWebView2WebErrorStatus.OperationCanceled)
            {
                // Kullanıcı iptali değilse ve adres gerçek bir web adresiyse hata katmanını göster.
                // İndirme kaynaklı iptallerde (örn. GitHub release dosyası) sayfa olduğu gibi kalır:
                // WebView2 indirmeyi başlatıp gezinmeyi iptal eder; bu bir hata değildir.
                var failedUrl = !string.IsNullOrWhiteSpace(entry.NavigatingUrl) ? entry.NavigatingUrl : core.Source;

                // URL sanılıp girilen ama çözülemeyen basit adresleri aramaya düşür (rezil hata sayfası yerine).
                if (e.WebErrorStatus == CoreWebView2WebErrorStatus.HostNameNotResolved &&
                    Uri.TryCreate(failedUrl, UriKind.Absolute, out var guessed) &&
                    (guessed.Scheme == Uri.UriSchemeHttp || guessed.Scheme == Uri.UriSchemeHttps) &&
                    (string.IsNullOrEmpty(guessed.AbsolutePath) || guessed.AbsolutePath == "/") &&
                    string.IsNullOrEmpty(guessed.Query) && string.IsNullOrEmpty(guessed.Fragment) &&
                    !string.Equals(guessed.Host, "localhost", StringComparison.OrdinalIgnoreCase))
                {
                    entry.FailedUrl = null;
                    entry.NavigatingUrl = null;
                    entry.FailureStatus = CoreWebView2WebErrorStatus.Unknown;
                    var q = guessed.Host;
                    DispatcherQueue.TryEnqueue(() =>
                    {
                        AddressBar.Text = q;
                        NavigateTo("https://www.google.com/search?q=" + Uri.EscapeDataString(q));
                    });
                    return;
                }
                if (!string.IsNullOrWhiteSpace(failedUrl) && Uri.TryCreate(failedUrl, UriKind.Absolute, out var failedUri) &&
                    (failedUri.Scheme == Uri.UriSchemeHttp || failedUri.Scheme == Uri.UriSchemeHttps) &&
                    !IsLikelyDownloadUrl(failedUrl) && !WasRecentDownload(entry, failedUrl))
                {
                    entry.NavigatingUrl = failedUrl;
                    entry.FailedUrl = failedUrl;
                    entry.FailureStatus = e.WebErrorStatus;
                }
                else if (!string.IsNullOrWhiteSpace(failedUrl))
                {
                    // İndirme adresi: hata gösterme, adres çubuğu mevcut sayfada kalsın
                    entry.FailedUrl = null;
                    entry.NavigatingUrl = core.Source;
                }
            }

            if (IsActive(webView))
            {
                SyncBrowserState();
            }

            SaveSession();
        };
        core.DocumentTitleChanged += (s, e) => UpdateTabHeader(item, core.DocumentTitle);
        core.FaviconChanged += (s, e) => _ = UpdateTabIconAsync(webView, item);
        core.ContextMenuRequested += (s, args) => ShowContextMenu(webView, args);
        core.NewWindowRequested += (s, e) =>
        {
            if (string.IsNullOrWhiteSpace(e.Uri))
            {
                return;
            }

            // Kullanıcı istemi olmayan açılır pencereleri engelle (gizlilik/konfor)
            if (AppSettings.Current.BlockPopups && !e.IsUserInitiated)
            {
                e.Handled = true;
                DispatcherQueue.TryEnqueue(() => ShowToast("Açılır pencere engellendi."));
                return;
            }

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
        };
        core.PermissionRequested += async (s, e) =>
        {
            var deferral = e.GetDeferral();
            try
            {
                var origin = PermissionStore.NormalizeOrigin(e.Uri);
                var kind = PermissionKindName(e.PermissionKind);
                var saved = PermissionStore.GetDecision(origin, kind);

                if (saved == "allow")
                {
                    e.State = CoreWebView2PermissionState.Allow;
                    return;
                }
                if (saved == "deny")
                {
                    e.State = CoreWebView2PermissionState.Deny;
                    return;
                }

                // Kullanıcıya sor (UI thread)
                var tcs = new TaskCompletionSource<string>();
                DispatcherQueue.TryEnqueue(async () =>
                {
                    try
                    {
                        var result = await ShowPermissionPromptAsync(origin, kind);
                        tcs.TrySetResult(result);
                    }
                    catch
                    {
                        tcs.TrySetResult("ask");
                    }
                });

                var decision = await tcs.Task;
                if (decision == "allow")
                {
                    PermissionStore.Set(origin, kind, "allow");
                    e.State = CoreWebView2PermissionState.Allow;
                }
                else if (decision == "deny")
                {
                    PermissionStore.Set(origin, kind, "deny");
                    e.State = CoreWebView2PermissionState.Deny;
                }
                else
                {
                    e.State = CoreWebView2PermissionState.Default;
                }
            }
            catch
            {
                try { e.State = CoreWebView2PermissionState.Default; } catch { }
            }
            finally
            {
                try { deferral.Complete(); } catch { }
            }
        };

        core.DownloadStarting += (s, e) =>
        {
            var op = e.DownloadOperation;

            // İndirme, gezinmeyi iptal eder: bunu hata sayma (bkz. NavigationCompleted).
            // İptal bildirimi indirme başlangıcından önce geldiyse hata katmanını şimdi kaldır.
            entry.LastDownloadUrl = op.Uri;
            entry.LastDownloadAtUtc = DateTime.UtcNow;
            if (!string.IsNullOrWhiteSpace(entry.FailedUrl))
            {
                entry.FailedUrl = null;
                entry.FailureStatus = CoreWebView2WebErrorStatus.Unknown;
                entry.NavigatingUrl = core.Source;
                if (IsActive(webView))
                {
                    SyncBrowserState();
                }
            }

            ShowToast("İndiriliyor: " + FileNameOr(op.ResultFilePath));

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

            op.StateChanged += (s2, e2) =>
            {
                SavePath();
                if (op.State == CoreWebView2DownloadState.Completed)
                {
                    DispatcherQueue.TryEnqueue(() => ShowToast("İndirme tamamlandı: " + FileNameOr(op.ResultFilePath), success: true));
                }
                else if (op.State == CoreWebView2DownloadState.Interrupted)
                {
                    DispatcherQueue.TryEnqueue(() => ShowToast("İndirme başarısız: " + FileNameOr(op.ResultFilePath)));
                }
            };
            SavePath();
        };

        // Belge betikleri (arayuz/eklentiler/sag tik) yuklenmeden once kaydedilsin
        entry.ScriptsReady = RegisterDocumentScriptsAsync(core);
        return entry.ScriptsReady;
    }

    private static async Task RegisterDocumentScriptsAsync(CoreWebView2 core)
    {
        try
        {
            await core.AddScriptToExecuteOnDocumentCreatedAsync(BuildDocumentScript());
        }
        catch
        {
            // Eski WebView2 surumunde basarisiz olsa bile gezinme devam eder
        }
    }

    private void UpdateTabHeader(TabViewItem item, string title)
    {
        if (item.Header is TextBlock header)
        {
            var text = string.IsNullOrWhiteSpace(title) ? "Yeni sekme" : title;
            header.Text = text;

            // İpucu balonu kapalı (kullanıcı tercihi)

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
            if (obj is not TabViewItem item || item.Tag is not TabEntry entry)
            {
                continue;
            }

            var url = entry.WebView.CoreWebView2?.Source;
            if (string.IsNullOrEmpty(url))
            {
                url = entry.PendingUrl ?? string.Empty;
            }

            if (url.StartsWith("http://", StringComparison.OrdinalIgnoreCase) ||
                url.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
            {
                if (Tabs.SelectedItem is TabViewItem selectedTab && selectedTab == item)
                {
                    activeIndex = urls.Count;
                }

                urls.Add(entry.IsPinned ? "pin:" + url : url);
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

        // "pin:" ön eki eski oturum biçimiyle uyumludur: sabit sekmeler pinli geri gelir
        var planned = new List<(string Url, bool Pinned)>();
        foreach (var raw in session.Urls)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            var pinned = raw.StartsWith("pin:", StringComparison.OrdinalIgnoreCase);
            var url = pinned ? raw[4..] : raw;
            if (!IsInternalUrl(url))
            {
                planned.Add((url, pinned));
            }
        }

        if (planned.Count > 0)
        {
            var count = Math.Min(planned.Count, 10);
            for (var i = 0; i < count; i++)
            {
                AddTab(planned[i].Url, activate: false);
                if (planned[i].Pinned && Tabs.TabItems[i] is TabViewItem restoredItem &&
                    restoredItem.Tag is TabEntry restoredEntry)
                {
                    ApplyPinVisual(restoredEntry, true);
                }
            }

            var index = Math.Clamp(session.ActiveIndex, 0, Tabs.TabItems.Count - 1);
            Tabs.SelectedItem = Tabs.TabItems[index];
            return;
        }

        AddTab(AppSettings.Current.HomeUrl);
    }

    /// <summary>Sekme ikonunu sitenin favicon'u ile günceller.</summary>
    private static void UpdateTabAudioIcon(TabEntry entry)
    {
        try
        {
            var core = entry.WebView.CoreWebView2;
            if (core is null) return;
            if (core.IsMuted)
            {
                entry.Tab.IconSource = new FontIconSource { Glyph = "\uE74F", FontSize = 14 };
                return;
            }
        }
        catch { }

        // Sessiz değilse faviconu geri yükle
        _ = UpdateTabIconAsync(entry.WebView, entry.Tab);
    }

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

    private int _toastVersion;

    /// <summary>Kısa süreli bilgi balonu gösterir (indirme başladı/bitti vb.).</summary>
    private async void ShowToast(string message, bool success = false)
    {
        try
        {
            ToastText.Text = message;
            ToastIcon.Glyph = success ? "\uE73E" : "\uE896";
            ToastBar.Visibility = Visibility.Visible;

            var version = ++_toastVersion;
            await Task.Delay(4000);
            if (version == _toastVersion)
            {
                ToastBar.Visibility = Visibility.Collapsed;
            }
        }
        catch
        {
            // Bildirim gösterilemedi
        }
    }

    private static string FileNameOr(string path)
    {
        var name = string.IsNullOrWhiteSpace(path) ? string.Empty : Path.GetFileName(path);
        return string.IsNullOrWhiteSpace(name) ? "dosya" : name;
    }

    /// <summary>Başarıyla yüklenen http(s) sayfalarını geçmişe kaydeder.</summary>
    private static void RecordHistory(CoreWebView2 core)
    {
        var url = core.Source;
        if (string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        var title = string.IsNullOrWhiteSpace(core.DocumentTitle) ? url : core.DocumentTitle;
        HistoryStore.Add(url, title);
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
        "  if (window.top !== window) { return; }" +
        "  if (window.__zenitUiEnhance) { return; }" +
        "  window.__zenitUiEnhance = true;" +
        "  function inject(){" +
        "    try {" +
        "      if (document.getElementById('zenit-ui-enhance')) return;" +
        "      var style = document.createElement('style');" +
        "      style.id = 'zenit-ui-enhance';" +
        "      style.textContent = " +
        "        'html{scrollbar-width:thin;scrollbar-color:rgba(120,120,128,.45) transparent;}';" +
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
        "  if (window.top !== window) { return; }" +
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
        "    setTimeout(function () {" +
        "      if (!e.defaultPrevented) { return; }" +
        "      var media = mediaAt(x,y);" +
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

            if (root.TryGetProperty("zenitDownload", out _))
            {
                var downloadUrl = root.TryGetProperty("url", out var du) ? du.GetString() ?? string.Empty : string.Empty;
                if (!string.IsNullOrWhiteSpace(downloadUrl))
                {
                    _ = DownloadViaHostAsync(webView, downloadUrl);
                }
                return;
            }

            if (root.TryGetProperty("zenitMediaDownload", out _))
            {
                // Instagram gibi sitelerdeki medya üstü "İndir" düğmesi: akışlı ana uygulama indirmesi
                var mediaUrl = root.TryGetProperty("url", out var mdu) ? mdu.GetString() ?? string.Empty : string.Empty;
                var fileName = root.TryGetProperty("filename", out var fn) ? fn.GetString() ?? string.Empty : string.Empty;
                var mediaKind = root.TryGetProperty("kind", out var mk) ? mk.GetString() ?? string.Empty : string.Empty;
                if (!string.IsNullOrWhiteSpace(mediaUrl))
                {
                    _ = DownloadViaHostAsync(webView, mediaUrl, fileName, mediaKind);
                }
                return;
            }

            if (root.TryGetProperty("zenitToast", out var toastProp))
            {
                var toastMessage = root.TryGetProperty("message", out var tm) ? tm.GetString() ?? string.Empty : string.Empty;
                if (string.IsNullOrWhiteSpace(toastMessage) && toastProp.ValueKind == JsonValueKind.String)
                {
                    toastMessage = toastProp.GetString() ?? string.Empty;
                }
                if (!string.IsNullOrWhiteSpace(toastMessage))
                {
                    ShowToast(toastMessage);
                }
                return;
            }

            if (root.TryGetProperty("zenitPasswordCapture", out _))
            {
                var origin = root.TryGetProperty("origin", out var o) ? o.GetString() ?? string.Empty : string.Empty;
                var username = root.TryGetProperty("username", out var u) ? u.GetString() ?? string.Empty : string.Empty;
                var password = root.TryGetProperty("password", out var pw) ? pw.GetString() ?? string.Empty : string.Empty;
                if (AppSettings.Current.SavePasswords && !string.IsNullOrWhiteSpace(origin) && !string.IsNullOrWhiteSpace(password))
                {
                    DispatcherQueue.TryEnqueue(() => _ = OfferSavePasswordAsync(origin, username, password));
                }
                return;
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
        var has = false;

        if (!string.IsNullOrWhiteSpace(mediaUrl))
        {
            foreach (var item in BuildMediaItems(view, mediaUrl, mediaKind))
            {
                flyout.Items.Add(item);
            }
            has = true;
        }

        if (!string.IsNullOrEmpty(selection))
        {
            if (has) flyout.Items.Add(new MenuFlyoutSeparator());
            // Düzenlenebilir alanda "Kopyala" zaten aşağıda var: tekrar gösterme
            AddSelectionItems(flyout, view, selection, includeCopy: !editable);
            has = true;
        }

        if (editable)
        {
            if (has) flyout.Items.Add(new MenuFlyoutSeparator());
            AddEditItems(flyout, view);
            has = true;
        }

        if (has) flyout.Items.Add(new MenuFlyoutSeparator());
        AddPageItems(flyout, view);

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

    /// <summary>Sekme çubuğunda sağ tık: sekme işlemleri menüsü.</summary>
    private void Tabs_RightTapped(object sender, RightTappedRoutedEventArgs e)
    {
        if (FindTabItem(e.OriginalSource as DependencyObject) is not { } item || item.Tag is not TabEntry entry)
        {
            return;
        }

        var flyout = new MenuFlyout();
        flyout.Items.Add(CreateItem("Yenile", Symbol.Refresh, () =>
        {
            if (entry.WebView.CoreWebView2 is not null)
            {
                entry.WebView.Reload();
            }
        }));
        var isMuted = false;
        try { isMuted = entry.WebView.CoreWebView2?.IsMuted == true; } catch { }
        flyout.Items.Add(CreateItem(isMuted ? "Sesi aç" : "Sekmeyi sessize al",
            new FontIcon { Glyph = isMuted ? "\uE767" : "\uE74F", FontSize = 14 },
            () =>
            {
                try
                {
                    if (entry.WebView.CoreWebView2 is not null)
                    {
                        entry.WebView.CoreWebView2.IsMuted = !entry.WebView.CoreWebView2.IsMuted;
                        UpdateTabAudioIcon(entry);
                    }
                }
                catch { }
            }));
        flyout.Items.Add(CreateItem(entry.IsPinned ? "Sabiti kaldır" : "Sekmeyi sabitle",
            new FontIcon { Glyph = "\uE718", FontSize = 14 },
            () => TogglePin(entry)));
        flyout.Items.Add(CreateItem("Çoğalt", Symbol.Copy, () =>
        {
            var url = TabUrl(item);
            if (!string.IsNullOrWhiteSpace(url))
            {
                AddTab(url);
            }
        }));
        flyout.Items.Add(CreateItem("Adresi kopyala", Symbol.Link, () => CopyText(TabUrl(item))));
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Kapat", Symbol.Cancel, () => CloseTab(item)));
        flyout.Items.Add(CreateItem("Diğer sekmeleri kapat", Symbol.Delete, () => CloseOtherTabs(item)));
        flyout.Items.Add(CreateItem("Sağdakileri kapat", Symbol.Forward, () => CloseTabsAfter(item)));

        var position = e.GetPosition(Tabs);
        flyout.ShowAt(Tabs, new FlyoutShowOptions
        {
            Position = new Point(position.X, position.Y),
            ShowMode = FlyoutShowMode.Standard,
        });
        e.Handled = true;
    }

    private static TabViewItem? FindTabItem(DependencyObject? source)
    {
        while (source is not null)
        {
            if (source is TabViewItem item)
            {
                return item;
            }

            source = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(source);
        }

        return null;
    }

    private static string TabUrl(TabViewItem item) => item.Tag is TabEntry entry
        ? (entry.WebView.CoreWebView2?.Source ?? entry.PendingUrl ?? string.Empty)
        : string.Empty;

    private void CloseOtherTabs(TabViewItem keep)
    {
        foreach (var obj in Tabs.TabItems.ToList())
        {
            if (obj is TabViewItem item && item != keep)
            {
                if (item.Tag is TabEntry otherEntry && otherEntry.IsPinned)
                {
                    continue;
                }

                CloseTab(item);
            }
        }

        Tabs.SelectedItem = keep;
    }

    private void CloseTabsAfter(TabViewItem reference)
    {
        var items = Tabs.TabItems.ToList();
        var index = items.IndexOf(reference);
        if (index < 0)
        {
            return;
        }

        for (var i = items.Count - 1; i > index; i--)
        {
            if (items[i] is TabViewItem item &&
                !(item.Tag is TabEntry pinnedItem && pinnedItem.IsPinned))
            {
                CloseTab(item);
            }
        }
    }

    private void Tabs_AddTabButtonClick(TabView sender, object args)
    {
        AddTab(AppSettings.Current.HomeUrl);
        AddressBar.Focus(FocusState.Programmatic);
    }

    private void Tabs_TabCloseRequested(TabView sender, TabViewTabCloseRequestedEventArgs args) => CloseTab(args.Tab);

    /// <summary>Sekme çubuğunun boş alanına çift tıklayınca yeni sekme açar.</summary>
    private void Tabs_DoubleTapped(object sender, DoubleTappedRoutedEventArgs e)
    {
        var source = e.OriginalSource as DependencyObject;
        if (FindTabItem(source) is not null)
        {
            return;
        }

        // "+" düğmesine çift tıklamak iki sekme açmasın
        for (var d = source; d is not null; d = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(d))
        {
            if (d is ButtonBase)
            {
                return;
            }
        }

        AddTab(AppSettings.Current.HomeUrl);
        AddressBar.Focus(FocusState.Programmatic);
        e.Handled = true;
    }

    /// <summary>Sekmeye orta tıkla kapat (tarayıcı alışkanlığı).</summary>
    private void Tabs_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        if (!e.GetCurrentPoint(Tabs).Properties.IsMiddleButtonPressed)
        {
            return;
        }

        if (FindTabItem(e.OriginalSource as DependencyObject) is { } item)
        {
            CloseTab(item);
            e.Handled = true;
        }
    }

    /// <summary>Sekmeyi sabitler/kaldırır: sabit sekme en solda durur, kapatılamaz, oturumda pinli geri gelir.</summary>
    private void TogglePin(TabEntry entry)
    {
        var item = entry.Tab;
        var wasSelected = ReferenceEquals(Tabs.SelectedItem, item);

        ApplyPinVisual(entry, !entry.IsPinned);

        // Sabit sekmeler en solda kümelenir; sabiti kaldırılan da kümenin hemen sağına taşınır
        Tabs.TabItems.Remove(item);
        var insertAt = 0;
        foreach (var obj in Tabs.TabItems)
        {
            if (obj is TabViewItem other && other.Tag is TabEntry otherEntry && otherEntry.IsPinned)
            {
                insertAt++;
            }
            else
            {
                break;
            }
        }

        Tabs.TabItems.Insert(insertAt, item);

        if (wasSelected)
        {
            Tabs.SelectedItem = item;
        }

        SaveSession();
    }

    /// <summary>Pin görünümü: dar ikon sekme, kapatma düğmesi yok, başlık ipucu olarak durur.</summary>
    private static void ApplyPinVisual(TabEntry entry, bool pinned)
    {
        entry.IsPinned = pinned;
        var item = entry.Tab;
        item.IsClosable = !pinned;

        if (item.Header is TextBlock header)
        {
            header.Visibility = pinned ? Visibility.Collapsed : Visibility.Visible;
        }

        item.Width = pinned ? 44 : double.NaN;
        item.MinWidth = pinned ? 44 : 0;
        item.MaxWidth = pinned ? 44 : double.PositiveInfinity;
    }

    private void CloseTab(TabViewItem item)
    {
        if (item.Tag is TabEntry pinnedEntry && pinnedEntry.IsPinned)
        {
            ShowToast("Sabit sekme kapatılamaz. Önce sabiti kaldırın.");
            return;
        }

        if (item.Tag is TabEntry entry)
        {
            try { entry.WebView.Close(); } catch { }
            WebViewHost.Children.Remove(entry.HostGrid);
        }

        Tabs.TabItems.Remove(item);

        if (Tabs.TabItems.Count == 0)
        {
            AddTab(AppSettings.Current.HomeUrl);
        }

        SaveSession();
    }

    /// <summary>
    /// Aktif sekmeyi gösterir; arka plandaki sekmeleri düşük bellek hedefine
    /// alıp askıya alır (bellek ve CPU kullanımı belirgin düşer).
    /// </summary>
    private async void UpdateTabVisibilityAndSuspension()
    {
        // Hızlı sekme değişimlerinde eski çağrıların yeni durumu ezmemesi için sürüm
        var version = ++_suspensionVersion;
        var active = ActiveEntry;

        // 1) Görünürlük ve aktif sekmenin hemen devam etmesi (anında tepki)
        foreach (var obj in Tabs.TabItems)
        {
            if (version != _suspensionVersion)
            {
                return;
            }

            if (obj is not TabViewItem item || item.Tag is not TabEntry entry)
            {
                continue;
            }

            entry.HostGrid.Visibility = ReferenceEquals(entry, active) ? Visibility.Visible : Visibility.Collapsed;

            if (ReferenceEquals(entry, active))
            {
                EnsureTabInitialized(entry);
                if (entry.WebView.CoreWebView2 is { } activeCore)
                {
                    try
                    {
                        activeCore.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
                        if (entry.Suspended)
                        {
                            activeCore.Resume();
                            entry.Suspended = false;
                        }
                    }
                    catch
                    {
                        // Eski WebView2 sürümünde olmayabilir
                    }
                }
            }
        }

        // 2) Arka plan sekmelerini hemen değil, kısa bir gecikmeden sonra askıya al.
        // Böylece hızlı sekme geçişlerinde askıya al/geri aç titreşimi olmaz;
        // video oynatırken sekme değişimleri takılmaz.
        try
        {
            await Task.Delay(900);
        }
        catch
        {
            return;
        }

        if (version != _suspensionVersion)
        {
            return;
        }

        foreach (var obj in Tabs.TabItems)
        {
            if (version != _suspensionVersion)
            {
                return;
            }

            if (obj is not TabViewItem item || item.Tag is not TabEntry entry || ReferenceEquals(entry, active))
            {
                continue;
            }

            var core = entry.WebView.CoreWebView2;
            if (core is null || entry.Suspended)
            {
                continue;
            }

            // Ses çalan sekmeyi askıya alma (YouTube Music vb. arka planda çalsın)
            if (entry.IsPlayingAudio)
            {
                try { core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal; } catch { }
                continue;
            }

            try
            {
                core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
                if (entry.IsLoading)
                {
                    continue; // yüklenmekte olan sayfayı bölme
                }

                var suspended = await core.TrySuspendAsync();
                if (version != _suspensionVersion)
                {
                    // Bu arada sekme aktif oldu: askıyı geri al
                    if (suspended)
                    {
                        try { core.Resume(); } catch { }
                    }
                    return;
                }

                entry.Suspended = suspended;
            }
            catch
            {
                // Askıya alınamadı (indirme, iletişim kutusu vb. açık olabilir)
            }
        }
    }

    private void GoHome()
    {
        CloseInternalSheet();
        if (ActiveEntry is { } entry)
        {
            entry.FailedUrl = null;
            entry.FailureStatus = CoreWebView2WebErrorStatus.Unknown;
        }
        if (ActiveView is { } view && Uri.TryCreate(AppSettings.Current.HomeUrl, UriKind.Absolute, out var uri))
        {
            view.Source = uri;
        }
        SyncBrowserState();
    }

    private sealed class OmniboxSuggestion
    {
        public string Title { get; init; } = string.Empty;
        public string Url { get; init; } = string.Empty;
        public string Glyph { get; init; } = "\uE721"; // arama
        public string Kind { get; init; } = "search"; // search, url, history, bookmark
    }

    private readonly List<OmniboxSuggestion> _omniboxSuggestions = new();
    private bool _suppressOmnibox;
    private CancellationTokenSource? _omniboxCts;

    private void OmniboxPopup_Closed(object? sender, object e)
    {
        try { OmniboxList.SelectedIndex = -1; } catch { }
    }

    private void RootGrid_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        // Omnibox açıksa ve tıklama adres çubuğu dışında ise kapat
        if (!OmniboxPopup.IsOpen) return;
        try
        {
            var src = e.OriginalSource as DependencyObject;
            var cur = src;
            while (cur is not null)
            {
                if (ReferenceEquals(cur, AddressBar) || ReferenceEquals(cur, OmniboxBorder) || ReferenceEquals(cur, OmniboxList))
                    return;
                cur = Microsoft.UI.Xaml.Media.VisualTreeHelper.GetParent(cur);
            }
        }
        catch { }
        HideOmnibox();
    }

    private async void AddressBar_TextChanged(object sender, TextChangedEventArgs e)
    {
        if (_suppressOmnibox || AddressBar.FocusState == FocusState.Unfocused)
        {
            return;
        }

        var query = AddressBar.Text?.Trim() ?? string.Empty;
        if (query.Length == 0)
        {
            _omniboxCts?.Cancel();
            HideOmnibox();
            return;
        }

        _omniboxCts?.Cancel();
        var cts = new CancellationTokenSource();
        _omniboxCts = cts;
        try { await Task.Delay(60, cts.Token); }
        catch (TaskCanceledException) { return; }
        if (cts.IsCancellationRequested || _suppressOmnibox || AddressBar.FocusState == FocusState.Unfocused) return;

        var current = AddressBar.Text?.Trim() ?? string.Empty;
        if (!string.Equals(current, query, StringComparison.Ordinal)) return;

        var suggestions = BuildOmniboxSuggestions(current);
        ShowOmnibox(suggestions);
    }

    private List<OmniboxSuggestion> BuildOmniboxSuggestions(string query)
    {
        var list = new List<OmniboxSuggestion>();
        var q = query.Trim();
        var qLower = q.ToLowerInvariant();

        // Doğrudan URL önerisi
        if (LooksLikeUrl(q))
        {
            var url = q.Contains("://") ? q : "https://" + q;
            list.Add(new OmniboxSuggestion
            {
                Title = url,
                Url = url,
                Glyph = "\uE774",
                Kind = "url",
            });
        }

        // Favoriler
        foreach (var b in BookmarkStore.GetAll())
        {
            if (list.Count >= 7) break;
            if (ContainsIgnoreCase(b.Title, qLower) || ContainsIgnoreCase(b.Url, qLower))
            {
                list.Add(new OmniboxSuggestion
                {
                    Title = string.IsNullOrWhiteSpace(b.Title) ? b.Url : b.Title,
                    Url = b.Url,
                    Glyph = "\uE734",
                    Kind = "bookmark",
                });
            }
        }

        // Geçmiş (en son ziyaretler)
        foreach (var h in HistoryStore.GetAll())
        {
            if (list.Count >= 8) break;
            if (!ContainsIgnoreCase(h.Title, qLower) && !ContainsIgnoreCase(h.Url, qLower))
            {
                continue;
            }

            // Aynı URL tekrarını ekleme
            if (list.Any(x => string.Equals(x.Url, h.Url, StringComparison.OrdinalIgnoreCase)))
            {
                continue;
            }

            list.Add(new OmniboxSuggestion
            {
                Title = string.IsNullOrWhiteSpace(h.Title) ? h.Url : h.Title,
                Url = h.Url,
                Glyph = "\uE81C",
                Kind = "history",
            });
        }

        // Arama önerisi (her zaman sonda)
        var searchUrl = "https://www.google.com/search?q=" + Uri.EscapeDataString(q);
        if (!list.Any(x => string.Equals(x.Url, searchUrl, StringComparison.OrdinalIgnoreCase)))
        {
            list.Add(new OmniboxSuggestion
            {
                Title = $"\"{q}\" ara",
                Url = searchUrl,
                Glyph = "\uE721",
                Kind = "search",
            });
        }

        return list.Take(8).ToList();
    }

    private static bool ContainsIgnoreCase(string? text, string qLower)
        => !string.IsNullOrEmpty(text) && text.ToLowerInvariant().Contains(qLower);

    private void ShowOmnibox(List<OmniboxSuggestion> suggestions)
    {
        _omniboxSuggestions.Clear();
        _omniboxSuggestions.AddRange(suggestions);

        OmniboxList.Items.Clear();
        foreach (var s in _omniboxSuggestions)
        {
            var row = new Grid { Padding = new Thickness(10, 8, 10, 8), ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(20) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var icon = new FontIcon
            {
                Glyph = s.Glyph,
                FontSize = 13,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitSecondaryTextBrush"],
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(icon, 0);
            row.Children.Add(icon);

            var textPanel = new StackPanel { Spacing = 1 };
            textPanel.Children.Add(new TextBlock
            {
                Text = s.Title,
                FontSize = 13,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxLines = 1,
            });
            if (!string.Equals(s.Title, s.Url, StringComparison.Ordinal) && s.Kind != "search")
            {
                textPanel.Children.Add(new TextBlock
                {
                    Text = FormatUrlForDisplay(s.Url),
                    FontSize = 11,
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitSecondaryTextBrush"],
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxLines = 1,
                });
            }
            Grid.SetColumn(textPanel, 1);
            row.Children.Add(textPanel);

            OmniboxList.Items.Add(new ListViewItem { Content = row, Tag = s, MinHeight = 40 });
        }

        if (_omniboxSuggestions.Count == 0)
        {
            HideOmnibox();
            return;
        }

        try
        {
            // Adres çubuğunun tam altına hizala (sayfa koordinatına göre)
            var transform = AddressBar.TransformToVisual(this);
            var pos = transform.TransformPoint(new Point(0, AddressBar.ActualHeight + 6));
            OmniboxPopup.HorizontalOffset = pos.X;
            OmniboxPopup.VerticalOffset = pos.Y;
            OmniboxBorder.Width = Math.Max(AddressBar.ActualWidth, 320);
            OmniboxPopup.IsOpen = true;
        }
        catch
        {
            // Açılmadı
        }
    }

    private void HideOmnibox()
    {
        try
        {
            OmniboxPopup.IsOpen = false;
        }
        catch { }
    }

    private void OmniboxSuggestion_Click(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is ListViewItem item && item.Tag is OmniboxSuggestion s)
        {
            _suppressOmnibox = true;
            try
            {
                AddressBar.Text = s.Url;
            }
            finally
            {
                _suppressOmnibox = false;
            }
            HideOmnibox();
            NavigateTo(s.Url);
        }
    }

    private void AddressBar_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Down && OmniboxPopup.IsOpen)
        {
            e.Handled = true;
            var next = OmniboxList.SelectedIndex + 1;
            if (next >= OmniboxList.Items.Count) next = 0;
            OmniboxList.SelectedIndex = next;
            if (next >= 0 && next < OmniboxList.Items.Count) OmniboxList.ScrollIntoView(OmniboxList.Items[next]);
            return;
        }

        if (e.Key == Windows.System.VirtualKey.Up && OmniboxPopup.IsOpen)
        {
            e.Handled = true;
            var prev = OmniboxList.SelectedIndex - 1;
            if (prev < 0) prev = OmniboxList.Items.Count - 1;
            OmniboxList.SelectedIndex = prev;
            if (prev >= 0 && prev < OmniboxList.Items.Count) OmniboxList.ScrollIntoView(OmniboxList.Items[prev]);
            return;
        }

        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            if (OmniboxPopup.IsOpen && OmniboxList.SelectedIndex >= 0 && OmniboxList.SelectedIndex < _omniboxSuggestions.Count)
            {
                var selected = _omniboxSuggestions[OmniboxList.SelectedIndex];
                HideOmnibox();
                NavigateTo(selected.Url);
                return;
            }

            HideOmnibox();
            NavigateTo(AddressBar.Text);
        }
        else if (e.Key == Windows.System.VirtualKey.Escape)
        {
            if (OmniboxPopup.IsOpen)
            {
                HideOmnibox();
            }
            else
            {
                _suppressOmnibox = true;
                try { AddressBar.Text = FormatUrlForDisplay(GetCurrentUrl()); } finally { _suppressOmnibox = false; }
                ActiveView?.Focus(FocusState.Programmatic);
            }
        }
    }

    private void AddressBar_GotFocus(object sender, RoutedEventArgs e)
    {
        // Düzenlerken sola hizala, tam URL'yi göster ve seç
        _suppressOmnibox = true;
        try
        {
            AddressBar.TextAlignment = TextAlignment.Left;
            AddressBar.HorizontalContentAlignment = HorizontalAlignment.Left;
            AddressBar.Text = GetCurrentUrl();
            AddressBar.SelectAll();
        }
        finally
        {
            _suppressOmnibox = false;
        }
    }

    private async void AddressBar_LostFocus(object sender, RoutedEventArgs e)
    {
        // Gecikme: öneri tıklamasının işlenmesine fırsat ver
        await Task.Delay(150);
        HideOmnibox();
        SyncBrowserState();
    }

    /// <summary>Adres çubuğundaki güvenlik ikonunu URL şemasına göre günceller.</summary>
    private void UpdateAddressIcon(string url)
    {
        var hasUrl = !string.IsNullOrEmpty(url);
        AddressSiteButton.Visibility = hasUrl ? Visibility.Visible : Visibility.Collapsed;
        AddressFavoriteButton.Visibility = hasUrl ? Visibility.Visible : Visibility.Collapsed;
        if (!hasUrl) return;

        AddressLockIcon.Glyph = url.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
            ? "\uE72E" // kilit
            : "\uE7BA"; // güvenli değil
    }

    private void AddressSite_Click(object sender, RoutedEventArgs e)
    {
        var url = GetCurrentUrl();
        if (string.IsNullOrWhiteSpace(url)) return;
        Uri.TryCreate(url, UriKind.Absolute, out var uri);
        var host = uri?.Host ?? url;
        var isHttps = string.Equals(uri?.Scheme, "https", StringComparison.OrdinalIgnoreCase);
        var isInternal = IsInternalUrl(url);

        var panel = new StackPanel { Spacing = 10, MinWidth = 300, Padding = new Thickness(4) };
        var titleRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10 };
        titleRow.Children.Add(new FontIcon
        {
            Glyph = isInternal ? "\uE946" : (isHttps ? "\uE72E" : "\uE7BA"),
            FontSize = 18,
            VerticalAlignment = VerticalAlignment.Center,
        });
        titleRow.Children.Add(new TextBlock
        {
            Text = isInternal ? "Zenit sayfası" : (isHttps ? "Bağlantı güvenli" : "Güvenli değil"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(titleRow);

        var desc = isInternal
            ? "Bu yerleşik bir Zenit sayfasıdır."
            : (isHttps
                ? $"{host} ile bağlantı şifreli (HTTPS)."
                : $"{host} güvenli bağlantı kullanmıyor (HTTP). Bilgi gönderirken dikkat edin.");
        panel.Children.Add(new TextBlock
        {
            Text = desc,
            TextWrapping = TextWrapping.Wrap,
            FontSize = 12,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitSecondaryTextBrush"],
        });

        panel.Children.Add(new TextBlock
        {
            Text = host,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            Opacity = 0.9,
        });

        if (!isInternal && uri is not null)
        {
            try
            {
                var origin = uri.GetLeftPart(UriPartial.Authority);
                var permCount = PermissionStore.All().Count(x => string.Equals(x.Origin, origin, StringComparison.OrdinalIgnoreCase));
                var permText = permCount == 0
                    ? "Bu site için kayıtlı özel izin yok."
                    : $"Bu site için {permCount} kayıtlı izin var.";
                panel.Children.Add(new TextBlock
                {
                    Text = permText,
                    FontSize = 12,
                    TextWrapping = TextWrapping.Wrap,
                    Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitSecondaryTextBrush"],
                });
            }
            catch { }
        }

        var copyBtn = new Button { Content = "Site adresini kopyala", HorizontalAlignment = HorizontalAlignment.Stretch };
        copyBtn.Click += (_, _) => { CopyText(url); };
        panel.Children.Add(copyBtn);

        var settingsBtn = new Button { Content = "Gizlilik / izin ayarları", HorizontalAlignment = HorizontalAlignment.Stretch };
        settingsBtn.Click += (_, _) => MainPage.Current?.NavigateTo("zenit://settings");
        panel.Children.Add(settingsBtn);

        var flyout = new Flyout
        {
            Content = panel,
            Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedLeft,
        };
        flyout.ShowAt(AddressSiteButton);
    }

    private void AddressFavorite_Click(object sender, RoutedEventArgs e)
    {
        var url = GetCurrentUrl();
        if (string.IsNullOrWhiteSpace(url) || IsInternalUrl(url))
        {
            ShowToast("Bu sayfa favorilere eklenemez.");
            return;
        }

        var existing = BookmarkStore.Get(url);
        var wasNew = existing is null;
        if (existing is null)
        {
            var title = ActiveView?.CoreWebView2?.DocumentTitle;
            if (string.IsNullOrWhiteSpace(title)) title = url;
            BookmarkStore.AddOrUpdate(url, title);
            existing = BookmarkStore.Get(url);
            UpdateFavoriteIcon(url);
            ShowToast("Favorilere eklendi.", success: true);
        }

        var nameBox = new TextBox { Text = existing?.Title ?? url, Header = "Ad", MinWidth = 260 };
        var urlText = new TextBlock
        {
            Text = url,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Opacity = 0.8,
            IsTextSelectionEnabled = true,
            MaxWidth = 300,
        };
        var removeBtn = new Button { Content = "Kaldır", HorizontalAlignment = HorizontalAlignment.Stretch };
        var doneBtn = new Button
        {
            Content = "Bitti",
            Style = (Style)Application.Current.Resources["ZenitAccentButtonStyle"],
            HorizontalAlignment = HorizontalAlignment.Stretch,
        };

        var panel = new StackPanel { Spacing = 10, MinWidth = 300, Padding = new Thickness(4) };
        panel.Children.Add(new TextBlock
        {
            Text = wasNew ? "Favorilere eklendi" : "Favoriyi düzenle",
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            FontSize = 15,
        });
        panel.Children.Add(nameBox);
        panel.Children.Add(urlText);
        var actions = new Grid { ColumnSpacing = 8 };
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        actions.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        Grid.SetColumn(removeBtn, 0);
        Grid.SetColumn(doneBtn, 1);
        actions.Children.Add(removeBtn);
        actions.Children.Add(doneBtn);
        panel.Children.Add(actions);

        var flyout = new Flyout
        {
            Content = panel,
            Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight,
        };
        removeBtn.Click += (_, _) =>
        {
            BookmarkStore.Remove(url);
            UpdateFavoriteIcon(url);
            flyout.Hide();
            ShowToast("Favori kaldırıldı.");
        };
        doneBtn.Click += (_, _) =>
        {
            BookmarkStore.AddOrUpdate(url, nameBox.Text ?? url);
            UpdateFavoriteIcon(url);
            flyout.Hide();
        };
        flyout.Closed += (_, _) =>
        {
            if (BookmarkStore.Contains(url))
            {
                var name = nameBox.Text;
                BookmarkStore.AddOrUpdate(url, string.IsNullOrWhiteSpace(name) ? url : name);
                UpdateFavoriteIcon(url);
            }
        };
        flyout.ShowAt(AddressFavoriteButton);
    }

    /// <summary>Adres çubuğundaki yıldızı favori durumuna göre doldurur.</summary>
    private void UpdateFavoriteIcon(string url)
    {
        AddressFavoriteIcon.Glyph = BookmarkStore.Contains(url) ? "\uE735" : "\uE734";
    }

    public async void NavigateTo(string urlText)
    {
        var entry = ActiveEntry;
        var view = ActiveView;
        if (entry is null || view is null)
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
            OpenInternalSheet(text);
            AddressBar.Text = FormatUrlForDisplay(GetCurrentUrl());
            return;
        }

        CloseInternalSheet();

        Uri? targetUri = null;
        if (LooksLikeUrl(text))
        {
            if (!text.Contains("://")) text = "https://" + text;
            Uri.TryCreate(text, UriKind.Absolute, out targetUri);
        }
        else
        {
            targetUri = new Uri("https://www.google.com/search?q=" + Uri.EscapeDataString(text));
        }

        if (targetUri is null) return;

        // HTTPS-Only: HTTP adreslerini (localhost hariç) HTTPS'e yükselt
        if (AppSettings.Current.HttpsOnlyMode &&
            string.Equals(targetUri.Scheme, Uri.UriSchemeHttp, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(targetUri.Host, "localhost", StringComparison.OrdinalIgnoreCase) &&
            targetUri.Host != "127.0.0.1" && targetUri.Host != "::1")
        {
            try
            {
                var b = new UriBuilder(targetUri) { Scheme = Uri.UriSchemeHttps, Port = targetUri.IsDefaultPort ? -1 : targetUri.Port };
                if (targetUri.IsDefaultPort) b.Port = -1;
                targetUri = b.Uri;
            }
            catch { }
        }

        // Takip parametrelerini temizle (utm, fbclid, gclid...)
        if (AppSettings.Current.CleanTrackingUrls)
        {
            var cleaned = UrlCleaner.Clean(targetUri.ToString());
            if (Uri.TryCreate(cleaned, UriKind.Absolute, out var cleanedUri))
            {
                targetUri = cleanedUri;
            }
        }

        try
        {
            if (view.CoreWebView2 is null)
            {
                await view.EnsureCoreWebView2Async(await WebViewEnvironment.GetAsync());
                if (view.CoreWebView2 is null)
                {
                    return;
                }

                try
                {
                    await AttachCoreEvents(entry);
                }
                catch
                {
                    // Betik kaydi basarisiz olsa da gezinme devam etsin
                }
            }

            view.Source = targetUri;
            view.Focus(FocusState.Programmatic);
        }
        catch { }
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
        var entry = ActiveEntry;
        var view = ActiveView;
        if (entry is not null)
        {
            if (!string.IsNullOrWhiteSpace(entry.FailedUrl))
            {
                return entry.FailedUrl;
            }
            if (entry.IsLoading && !string.IsNullOrWhiteSpace(entry.NavigatingUrl))
            {
                return entry.NavigatingUrl;
            }
        }
        var url = view?.CoreWebView2?.Source;
        if (string.IsNullOrEmpty(url))
        {
            url = entry?.PendingUrl;
        }

        return url ?? view?.Source?.ToString() ?? string.Empty;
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

    /// <summary>zenit:// sayfasını içerik alanının üzerinde açılır pencere (sheet) olarak açar.</summary>
    private void OpenInternalSheet(string url)
    {
        var name = InternalPageName(url);
        if (string.IsNullOrEmpty(name))
        {
            name = "newtab";
        }

        (InternalTitleText.Text, InternalSubtitleText.Text) = name switch
        {
            "settings" or "ayarlar" => ("Ayarlar", "Zenit'i kendinize göre ayarlayın"),
            "downloads" or "indirilenler" => ("İndirilenler", "İndirdiğiniz dosyalar ve devam eden indirmeler"),
            "profile" or "profil" => ("Profil", "Tarayıcı profiliniz ve yerel verileriniz"),
            "history" or "gecmis" => ("Geçmiş", "Ziyaret ettiğiniz sayfalar"),
            "bookmarks" or "favoriler" => ("Favoriler", "Kaydettiğiniz sayfalar"),
            "extensions" or "uzantilar" or "eklentiler" => ("Eklentiler", "Yerleşik eklentileri yönetin"),
            "about" or "hakkinda" => ("Hakkında", "Sürüm ve proje bilgisi"),
            _ => ("Yeni Sekme", "Hızlı ve sade gezinme"),
        };

        SizeInternalSheet();
        InternalFrame.Navigate(PageTypeFor(name));
        InternalOverlay.Visibility = Visibility.Visible;
        WebViewHost.IsHitTestVisible = false;
        InternalCloseButton.Focus(FocusState.Programmatic);
    }

    /// <summary>Açık sheet'i kapatır ve adres çubuğunu aktif sekmeye geri döndürür.</summary>
    private void CloseInternalSheet()
    {
        if (InternalOverlay.Visibility != Visibility.Visible)
        {
            return;
        }

        InternalOverlay.Visibility = Visibility.Collapsed;
        WebViewHost.IsHitTestVisible = true;
    }

    private static Type PageTypeFor(string name) => name switch
    {
        "settings" or "ayarlar" => typeof(SettingsPage),
        "downloads" or "indirilenler" => typeof(DownloadsPage),
        "profile" or "profil" => typeof(ProfilePage),
        "history" or "gecmis" => typeof(HistoryPage),
        "bookmarks" or "favoriler" => typeof(BookmarksPage),
        "extensions" or "uzantilar" or "eklentiler" => typeof(ExtensionsPage),
        "about" or "hakkinda" => typeof(AboutPage),
        _ => typeof(NewTabPage),
    };

    /// <summary>Sheet boyutunu pencereye göre ayarlar (küçük pencerede de taşmaz).</summary>
    private void SizeInternalSheet()
    {
        var w = WebViewHost.ActualWidth;
        var h = WebViewHost.ActualHeight;
        if (w <= 0 || h <= 0)
        {
            return;
        }

        // Boyut degismediyse layout'u gecersiz kilma (sayfalar sikismasin: en az 380 genislik)
        var width = Math.Min(w, Math.Min(1100, Math.Max(380, w - 64)));
        var height = Math.Min(h, Math.Min(780, Math.Max(260, h - 48)));
        if (InternalSheet.Width != width)
        {
            InternalSheet.Width = width;
        }
        if (InternalSheet.Height != height)
        {
            InternalSheet.Height = height;
        }
    }

    private void InternalClose_Click(object sender, RoutedEventArgs e) => CloseInternalSheet();

    private void InternalBackdrop_Tapped(object sender, TappedRoutedEventArgs e) => CloseInternalSheet();

    private void InternalCloseAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        CloseInternalSheet();
    }

    private void InternalOverlay_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        if (InternalOverlay.Visibility == Visibility.Visible)
        {
            SizeInternalSheet();
        }
    }

    /// <summary>Adres çubuğunu ve gezinme butonlarını aktif sekmeye göre eşitler.</summary>
    private void SyncBrowserState()
    {
        var view = ActiveView;
        var fullUrl = GetCurrentUrl();
        UpdateAddressIcon(fullUrl);
        UpdateFavoriteIcon(fullUrl);

        if (AddressBar.FocusState == FocusState.Unfocused)
        {
            AddressBar.Text = FitForAddressBar(FormatUrlForDisplay(fullUrl), AddressBar.ActualWidth);
            AddressBar.TextAlignment = TextAlignment.Center;
            AddressBar.HorizontalContentAlignment = HorizontalAlignment.Center;
        }

        BtnGeri.IsEnabled = view?.CanGoBack == true;
        BtnIleri.IsEnabled = view?.CanGoForward == true;

        // Yükleniyor: ince ilerleme çizgisi + yenile düğmesi "Durdur" olur
        var loading = ActiveEntry?.IsLoading == true;
        ReloadIcon.Glyph = loading ? "\uE711" : "\uE72C";
        PageProgress.Visibility = loading ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(BtnYenile, loading ? "Durdur" : "Yenile");
        UpdateErrorOverlay();
    }

    // İndirme olarak açılacak dosya uzantıları (GitHub release, arşiv, kurulum vb.).
    private static readonly HashSet<string> DownloadExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".exe", ".msi", ".zip", ".rar", ".7z", ".tar", ".gz", ".bz2", ".xz",
        ".dmg", ".pkg", ".deb", ".rpm", ".apk", ".iso", ".img", ".bin", ".run", ".appimage",
        ".doc", ".docx", ".xls", ".xlsx", ".ppt", ".pptx",
        ".mp3", ".mp4", ".mov", ".avi", ".mkv", ".webm", ".wav", ".flac", ".ogg", ".m4a", ".3gp",
    };

    /// <summary>Adres bir dosya indirmesi gibi görünüyorsa hata katmanı göstermeyiz.</summary>
    private static bool IsLikelyDownloadUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url) || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return false;
        }

        if (string.Equals(uri.Host, "release-assets.githubusercontent.com", StringComparison.OrdinalIgnoreCase))
        {
            return true; // GitHub release dosyaları
        }

        var path = uri.AbsolutePath;
        if (path.IndexOf("/releases/download/", StringComparison.OrdinalIgnoreCase) >= 0)
        {
            return true;
        }

        var query = Uri.UnescapeDataString(uri.Query ?? string.Empty);
        if (query.IndexOf("attachment", StringComparison.OrdinalIgnoreCase) >= 0 &&
            (query.IndexOf("filename", StringComparison.OrdinalIgnoreCase) >= 0 ||
             query.IndexOf("content-disposition", StringComparison.OrdinalIgnoreCase) >= 0))
        {
            return true;
        }

        var ext = Path.GetExtension(path);
        return !string.IsNullOrEmpty(ext) && DownloadExtensions.Contains(ext);
    }

    /// <summary>Bu adres için yakın zamanda indirme başladı mı (gezinme iptali hata değildir).</summary>
    private static bool WasRecentDownload(TabEntry entry, string url)
        => !string.IsNullOrWhiteSpace(entry.LastDownloadUrl) &&
           string.Equals(entry.LastDownloadUrl, url, StringComparison.OrdinalIgnoreCase) &&
           entry.LastDownloadAtUtc != default &&
           (DateTime.UtcNow - entry.LastDownloadAtUtc) < TimeSpan.FromSeconds(30);

    /// <summary>Aktif sekmede açılamayan sayfa varsa anlaşılır hata katmanını gösterir.</summary>
    private void UpdateErrorOverlay()
    {
        var entry = ActiveEntry;
        if (entry is null || string.IsNullOrWhiteSpace(entry.FailedUrl) || IsLikelyDownloadUrl(entry.FailedUrl))
        {
            ErrorOverlay.Visibility = Visibility.Collapsed;
            return;
        }

        var (title, message, glyph) = DescribeNavigationError(entry.FailureStatus, entry.FailedUrl);
        ErrorTitle.Text = title;
        ErrorMessage.Text = message;
        ErrorIcon.Glyph = glyph;
        ErrorUrl.Text = FormatUrlForDisplay(entry.FailedUrl);
        ErrorOverlay.Visibility = Visibility.Visible;
    }

    private static (string Title, string Message, string Glyph) DescribeNavigationError(
        CoreWebView2WebErrorStatus status, string url)
    {
        var host = Uri.TryCreate(url, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host)
            ? uri.Host
            : url;
        const string Globe = "\uE774";
        const string Warning = "\uE7BA";

        return status switch
        {
            CoreWebView2WebErrorStatus.HostNameNotResolved =>
                ("Sunucu bulunamadı", $"\"{host}\" adresinin sunucusu bulunamadı. Adresi ve internet bağlantınızı kontrol edin.", Globe),
            CoreWebView2WebErrorStatus.Disconnected =>
                ("İnternet bağlantısı yok", "Cihazınız çevrimdışı görünüyor. Bağlantınız geldiğinde tekrar deneyin.", Globe),
            CoreWebView2WebErrorStatus.CannotConnect or CoreWebView2WebErrorStatus.ServerUnreachable =>
                ("Sunucuya bağlanılamadı", $"\"{host}\" şu anda bağlantıyı kabul etmiyor olabilir. Kısa süre sonra tekrar deneyin.", Warning),
            CoreWebView2WebErrorStatus.Timeout =>
                ("Bağlantı zaman aşımına uğradı", $"\"{host}\" çok yavaş yanıt veriyor. Bağlantınızı kontrol edip tekrar deneyin.", Warning),
            CoreWebView2WebErrorStatus.ConnectionAborted or CoreWebView2WebErrorStatus.ConnectionReset or
            CoreWebView2WebErrorStatus.ErrorHttpInvalidServerResponse or CoreWebView2WebErrorStatus.UnexpectedError =>
                ("Bağlantı kesildi", $"\"{host}\" ile bağlantı tamamlanamadı. Sayfayı yeniden yüklemeyi deneyin.", Warning),
            CoreWebView2WebErrorStatus.CertificateCommonNameIsIncorrect or CoreWebView2WebErrorStatus.CertificateExpired or
            CoreWebView2WebErrorStatus.CertificateIsInvalid or CoreWebView2WebErrorStatus.CertificateRevoked or
            CoreWebView2WebErrorStatus.ClientCertificateContainsErrors =>
                ("Güvenli bağlantı kurulamadı", $"\"{host}\" için güvenlik sertifikası geçerli değil. Bağlantınız güvenli olmayabilir.", Warning),
            CoreWebView2WebErrorStatus.RedirectFailed =>
                ("Yönlendirme başarısız", $"\"{host}\" adresi başka bir sayfaya yönlendirilirken hata oluştu.", Warning),
            CoreWebView2WebErrorStatus.ValidAuthenticationCredentialsRequired or CoreWebView2WebErrorStatus.ValidProxyAuthenticationRequired =>
                ("Kimlik doğrulama gerekli", $"\"{host}\" bu sayfayı açmak için oturum açmanızı istiyor.", Warning),
            _ => ("Sayfa açılamadı", $"\"{host}\" adresine şu anda ulaşılamıyor. İnternet bağlantınızı kontrol edip yeniden deneyin.", Warning),
        };
    }

    private void RetryActiveNavigation()
    {
        var entry = ActiveEntry;
        var url = entry?.FailedUrl;
        if (entry is null || string.IsNullOrWhiteSpace(url))
        {
            return;
        }

        entry.FailedUrl = null;
        entry.FailureStatus = CoreWebView2WebErrorStatus.Unknown;
        entry.IsLoading = true;
        SyncBrowserState();

        try
        {
            if (entry.WebView.CoreWebView2 is { } core)
            {
                core.Navigate(url);
            }
            else if (Uri.TryCreate(url, UriKind.Absolute, out var uri))
            {
                entry.WebView.Source = uri;
            }
        }
        catch
        {
            entry.IsLoading = false;
            SyncBrowserState();
        }
    }

    private void ErrorRetry_Click(object sender, RoutedEventArgs e) => RetryActiveNavigation();

    private void ErrorSearch_Click(object sender, RoutedEventArgs e)
    {
        var failed = ActiveEntry?.FailedUrl ?? string.Empty;
        var q = failed;
        if (Uri.TryCreate(failed, UriKind.Absolute, out var uri) && !string.IsNullOrWhiteSpace(uri.Host))
        {
            q = uri.Host;
        }
        if (string.IsNullOrWhiteSpace(q)) q = AddressBar.Text ?? string.Empty;
        NavigateTo("https://www.google.com/search?q=" + Uri.EscapeDataString(q.Trim()));
    }

    private void ErrorHome_Click(object sender, RoutedEventArgs e) => GoHome();

    /// <summary>
    /// Uzun URL'yi adres çubuğuna sığdırır: baş ve son kısmı korur, ortayı "…" ile kısaltır
    /// (böylece metin ortalanmış ve düzgün görünür, taşmaz).
    /// </summary>
    private static string FitForAddressBar(string text, double width)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var available = (width > 0 ? width : 720) - 88; // ikonlar ve iç boşluklar
        var maxChars = Math.Max(24, (int)(available / 7.0));
        if (text.Length <= maxChars)
        {
            return text;
        }

        var head = Math.Max(12, (int)(maxChars * 0.62));
        var tail = Math.Max(8, maxChars - head - 1);
        return string.Concat(text.AsSpan(0, head), "…", text.AsSpan(text.Length - tail));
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

    private void BtnGeri_Click(object sender, RoutedEventArgs e)
    {
        var view = ActiveView;
        if (view?.CanGoBack == true) view.GoBack();
    }

    private void BtnIleri_Click(object sender, RoutedEventArgs e)
    {
        var view = ActiveView;
        if (view?.CanGoForward == true) view.GoForward();
    }

    private void BtnYenile_Click(object sender, RoutedEventArgs e)
    {
        var entry = ActiveEntry;
        var view = entry?.WebView;
        if (entry is null || view is null) return;
        if (entry.IsLoading)
        {
            view.CoreWebView2?.Stop();
            entry.IsLoading = false;
            SyncBrowserState();
        }
        else if (!string.IsNullOrWhiteSpace(entry.FailedUrl))
        {
            RetryActiveNavigation();
        }
        else
        {
            view.Reload();
        }
    }

    private void BtnAnaSayfa_Click(object sender, RoutedEventArgs e) => GoHome();

    private void Tabs_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        HideCaptureOverlay();
        CloseInternalSheet();
        UpdateTabVisibilityAndSuspension();
        SyncBrowserState();
        UpdateWindowTitle();
        SaveSession();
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
        if (Tabs.SelectedItem is TabViewItem item) CloseTab(item);
    }

    private void FocusAddressAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        AddressBar.Focus(FocusState.Programmatic);
        AddressBar.SelectAll();
    }

    private void ReloadAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (ActiveEntry is { } entry && !string.IsNullOrWhiteSpace(entry.FailedUrl))
        {
            RetryActiveNavigation();
        }
        else
        {
            ActiveView?.Reload();
        }
    }

    private void MenuFind_Click(object sender, RoutedEventArgs e) => ShowFindBar();

    private async void MenuReader_Click(object sender, RoutedEventArgs e)
    {
        if (ActiveView?.CoreWebView2 is null)
        {
            ShowToast("Okuma modu için açık bir sayfa gerekir.");
            return;
        }

        try
        {
            var result = await ActiveView.ExecuteScriptAsync(ReaderMode.Script);
            var text = (result ?? string.Empty).Trim().Trim('"');
            if (text == "on") ShowToast("Okuma modu açıldı.", success: true);
            else if (text == "off") ShowToast("Okuma modu kapatıldı.");
            else ShowToast("Okuma modu bu sayfada açılamadı.");
        }
        catch
        {
            ShowToast("Okuma modu bu sayfada kullanılamıyor.");
        }
    }

    private void MenuPrint_Click(object sender, RoutedEventArgs e) => DoPrint();
    private void PrintAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        DoPrint();
    }

    private void DoPrint()
    {
        try
        {
            ActiveView?.CoreWebView2?.ShowPrintUI(Microsoft.Web.WebView2.Core.CoreWebView2PrintDialogKind.Browser);
        }
        catch
        {
            ShowToast("Yazdırma bu sayfada kullanılamıyor.");
        }
    }

    private void FindAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        if (FindBar.Visibility == Visibility.Visible)
        {
            if (FindBox.FocusState != FocusState.Unfocused)
            {
                HideFindBar();
                return;
            }
            FindBox.Focus(FocusState.Programmatic);
            FindBox.SelectAll();
            return;
        }
        ShowFindBar();
    }

    private void ShowFindBar()
    {
        FindBar.Visibility = Visibility.Visible;
        FindBox.Focus(FocusState.Programmatic);
        FindBox.SelectAll();
    }

    private void HideFindBar()
    {
        FindBar.Visibility = Visibility.Collapsed;
        FindStatus.Text = string.Empty;
        // Seçimi temizlemek için boş aramayı değil, odağı geri vermek yeterli.
        if (ActiveView is not null)
        {
            _ = ActiveView.Focus(FocusState.Programmatic);
        }
    }

    private async void FindBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Escape)
        {
            e.Handled = true;
            HideFindBar();
            return;
        }

        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            e.Handled = true;
            await RunFindAsync(forward: true);
        }
    }

    private async void FindNext_Click(object sender, RoutedEventArgs e) => await RunFindAsync(forward: true);
    private async void FindPrev_Click(object sender, RoutedEventArgs e) => await RunFindAsync(forward: false);
    private void FindClose_Click(object sender, RoutedEventArgs e) => HideFindBar();

    private async Task RunFindAsync(bool forward)
    {
        var query = FindBox.Text ?? string.Empty;
        if (string.IsNullOrEmpty(query) || ActiveView?.CoreWebView2 is null)
        {
            FindStatus.Text = string.Empty;
            return;
        }

        try
        {
            var q = JsonSerializer.Serialize(query);
            var back = forward ? "false" : "true";
            var script = "(function(){try{return !!window.find(" + q + ",false," + back + ",true,false,false,false);}catch(e){return false;}})()";
            var result = await ActiveView.ExecuteScriptAsync(script);
            var found = string.Equals(result?.Trim(), "true", StringComparison.OrdinalIgnoreCase);
            FindStatus.Text = found ? string.Empty : "Bulunamadı";
        }
        catch
        {
            // Sayfa hazır değil
        }
    }

    private void MenuZoomIn_Click(object sender, RoutedEventArgs e) => AdjustZoom(0.1);
    private void MenuZoomOut_Click(object sender, RoutedEventArgs e) => AdjustZoom(-0.1);
    private void MenuZoomReset_Click(object sender, RoutedEventArgs e) => SetZoom(1.0);

    private void ZoomInAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        AdjustZoom(0.1);
    }

    private void ZoomOutAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        AdjustZoom(-0.1);
    }

    private void ZoomResetAccelerator_Invoked(KeyboardAccelerator sender, KeyboardAcceleratorInvokedEventArgs args)
    {
        args.Handled = true;
        SetZoom(1.0);
    }

    private void AdjustZoom(double delta)
    {
        var view = ActiveView;
        if (view?.CoreWebView2 is null) return;
        try
        {
            var prop = view.GetType().GetProperty("ZoomFactor");
            if (prop is null || !prop.CanRead || !prop.CanWrite) return;
            var current = prop.GetValue(view) is double d ? d : 1.0;
            var next = Math.Clamp(current + delta, 0.25, 5.0);
            prop.SetValue(view, next);
        }
        catch { }
    }

    private void SetZoom(double factor)
    {
        var view = ActiveView;
        if (view?.CoreWebView2 is null) return;
        try
        {
            var prop = view.GetType().GetProperty("ZoomFactor");
            if (prop is null || !prop.CanWrite) return;
            prop.SetValue(view, Math.Clamp(factor, 0.25, 5.0));
        }
        catch { }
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

        // Yüklü uygulamaları yönet / kaldır
        var installedPanel = new StackPanel { Spacing = 4 };
        void RefreshInstalled()
        {
            installedPanel.Children.Clear();
            var apps = InstalledAppsStore.GetAll();
            if (apps.Count == 0)
            {
                installedPanel.Children.Add(new TextBlock
                {
                    Text = "Henüz yüklü uygulama yok.",
                    Style = CaptionStyle,
                });
                return;
            }

            foreach (var app in apps)
            {
                var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(0, 4, 0, 4) };
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = app.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                text.Children.Add(new TextBlock
                {
                    Text = FormatUrlForDisplay(app.Url),
                    Style = CaptionStyle,
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    MaxWidth = 280,
                });

                var removeButton = new Button { Content = "Kaldır", VerticalAlignment = VerticalAlignment.Center };
                removeButton.Click += (s2, e2) =>
                {
                    foreach (var shortcut in app.ShortcutPaths)
                    {
                        try
                        {
                            if (File.Exists(shortcut))
                            {
                                File.Delete(shortcut);
                            }
                        }
                        catch
                        {
                            // Kısayol silinemedi
                        }
                    }

                    InstalledAppsStore.Remove(app);
                    RefreshInstalled();
                };
                Grid.SetColumn(removeButton, 1);

                row.Children.Add(text);
                row.Children.Add(removeButton);
                installedPanel.Children.Add(row);
            }
        }

        RefreshInstalled();
        panel.Children.Add(new TextBlock { Text = "Yüklü uygulamalar", Style = SectionStyle, Margin = new Thickness(0, 8, 0, 0) });
        panel.Children.Add(installedPanel);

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
        var createdPaths = new List<string>();

        try
        {
            if (desktopToggle.IsOn)
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), name + ".lnk");
                CreateShortcut(path, exePath, arguments);
                created.Add("Masaüstü");
                createdPaths.Add(path);
            }

            if (startToggle.IsOn)
            {
                var path = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), name + ".lnk");
                CreateShortcut(path, exePath, arguments);
                created.Add("Başlat menüsü");
                createdPaths.Add(path);
            }

            InstalledAppsStore.Add(new InstalledApp(name, uri.ToString(), createdPaths));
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

    private void MenuHistory_Click(object sender, RoutedEventArgs e) => NavigateTo("zenit://history");

    private void MenuBookmarks_Click(object sender, RoutedEventArgs e) => NavigateTo("zenit://bookmarks");

    private static Style SectionStyle => (Style)Application.Current.Resources["ZenitSectionHeaderStyle"];

    private static Style CaptionStyle => (Style)Application.Current.Resources["ZenitCaptionStyle"];

    private static Style TitleStyle => (Style)Application.Current.Resources["ZenitTitleStyle"];

    private static Style SubtitleStyle => (Style)Application.Current.Resources["ZenitSubtitleStyle"];

    private void MainMenuFlyout_Opened(object sender, object e)
    {
        try { MenuIcon.Glyph = "\uE711"; } catch { } // X
        AnimateMenuIcon(90, 1.0);
    }

    private void MainMenuFlyout_Closed(object sender, object e)
    {
        AnimateMenuIcon(0, 1.0);
        try { MenuIcon.Glyph = "\uE712"; } catch { } // üç nokta
    }

    private void AnimateMenuIcon(double rotation, double scale)
    {
        try
        {
            var sb = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
            void Add(string prop, double to, int ms)
            {
                var a = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
                {
                    To = to,
                    Duration = new Microsoft.UI.Xaml.Duration(TimeSpan.FromMilliseconds(ms)),
                    EnableDependentAnimation = true,
                };
                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(a, MenuIconTransform);
                Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(a, prop);
                sb.Children.Add(a);
            }
            Add("Rotation", rotation, 180);
            Add("ScaleX", scale, 140);
            Add("ScaleY", scale, 140);
            sb.Begin();
        }
        catch { }
    }

    private WebView2? _fanPanelWebView;
    private static readonly string[] FanTeams =
    {
        "Galatasaray","Fenerbahçe","Beşiktaş","Trabzonspor","Başakşehir",
        "Adana Demirspor","Konyaspor","Antalyaspor","Sivasspor","Bursaspor",
        "Real Madrid","Barcelona","Manchester City","Liverpool","Arsenal",
        "Bayern Münih","PSG","Juventus","Inter","Milan"
    };

    private void InitFanPanel()
    {
        FanTeamCombo.Items.Clear();
        foreach (var t in FanTeams) FanTeamCombo.Items.Add(t);
        var team = string.IsNullOrWhiteSpace(AppSettings.Current.FanTeam) ? "Galatasaray" : AppSettings.Current.FanTeam;
        if (!FanTeams.Contains(team)) FanTeamCombo.Items.Add(team);
        FanTeamCombo.SelectedItem = team;
        FanPanelUrlBox_Compat(team);
        UpdateFanPanelHeader();
    }

    private void UpdateFanPanelHeader()
    {
        var team = CurrentFanTeam();
        FanPanelTeamLabel.Text = $"{team} için haber, skor ve fikstür.";
    }

    private string CurrentFanTeam()
    {
        var t = FanTeamCombo?.SelectedItem as string;
        if (!string.IsNullOrWhiteSpace(t)) return t;
        t = AppSettings.Current.FanTeam;
        return string.IsNullOrWhiteSpace(t) ? "Galatasaray" : t;
    }

    // eski alan kaldırıldı; uyumluluk için boş
    private void FanPanelUrlBox_Compat(string _) { }

    private async Task RestoreFanPanelAsync()
    {
        InitFanPanel();
        if (!AppSettings.Current.FanPanelOpen) return;
        FanPanel.Visibility = Visibility.Visible;
        await EnsureFanPanelAsync();
        NavigateFanPanel(FanUrlFor("news"));
    }

    private async void MenuFanPanel_Click(object sender, RoutedEventArgs e)
    {
        if (FanPanel.Visibility == Visibility.Visible)
        {
            FanPanel.Visibility = Visibility.Collapsed;
            AppSettings.Current.FanPanelOpen = false;
            AppSettings.Save();
            return;
        }

        InitFanPanel();
        FanPanel.Visibility = Visibility.Visible;
        AppSettings.Current.FanPanelOpen = true;
        AppSettings.Save();
        await EnsureFanPanelAsync();
        NavigateFanPanel(FanUrlFor("news"));
    }

    private async Task EnsureFanPanelAsync()
    {
        if (_fanPanelWebView is not null) return;
        var wv = new WebView2 { HorizontalAlignment = HorizontalAlignment.Stretch, VerticalAlignment = VerticalAlignment.Stretch };
        FanPanelHost.Children.Add(wv);
        _fanPanelWebView = wv;
        try
        {
            await wv.EnsureCoreWebView2Async(await WebViewEnvironment.GetAsync());
            wv.CoreWebView2.Settings.IsStatusBarEnabled = false;
            PrivacyService.ApplySettings(wv.CoreWebView2);
        }
        catch { }
    }

    private string FanUrlFor(string kind)
    {
        var team = Uri.EscapeDataString(CurrentFanTeam());
        return kind switch
        {
            "score" => "https://www.sofascore.com/tr/search?q=" + team,
            "fixture" => "https://www.google.com/search?q=" + team + "+fikst%C3%BCr+ma%C3%A7+program%C4%B1",
            "standings" => "https://www.google.com/search?q=" + team + "+puan+durumu",
            _ => "https://news.google.com/search?q=" + team + "&hl=tr&gl=TR&ceid=TR:tr",
        };
    }

    private void NavigateFanPanel(string? url)
    {
        var text = (url ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text)) return;
        if (LooksLikeUrl(text)) { if (!text.Contains("://")) text = "https://" + text; }
        else { text = "https://www.google.com/search?q=" + Uri.EscapeDataString(text); }
        if (AppSettings.Current.CleanTrackingUrls) text = UrlCleaner.Clean(text);
        if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            AppSettings.Current.FanPanelUrl = uri.ToString();
            AppSettings.Save();
            if (_fanPanelWebView?.CoreWebView2 is not null) _fanPanelWebView.Source = uri;
        }
    }

    private void FanPanelSetTeam_Click(object sender, RoutedEventArgs e)
    {
        var team = CurrentFanTeam();
        AppSettings.Current.FanTeam = team;
        AppSettings.Save();
        UpdateFanPanelHeader();
        NavigateFanPanel(FanUrlFor("news"));
        ShowToast($"{team} seçildi.", success: true);
    }

    private void FanTeamCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (FanTeamCombo?.SelectedItem is string team && !string.IsNullOrWhiteSpace(team))
        {
            AppSettings.Current.FanTeam = team;
            UpdateFanPanelHeader();
        }
    }

    private void FanTabNews_Click(object sender, RoutedEventArgs e) => NavigateFanPanel(FanUrlFor("news"));
    private void FanTabScore_Click(object sender, RoutedEventArgs e) => NavigateFanPanel(FanUrlFor("score"));
    private void FanTabFixture_Click(object sender, RoutedEventArgs e) => NavigateFanPanel(FanUrlFor("fixture"));
    private void FanTabStandings_Click(object sender, RoutedEventArgs e) => NavigateFanPanel(FanUrlFor("standings"));

    private async void FanGoal_Click(object sender, RoutedEventArgs e)
    {
        FanGoalText.Text = $"{CurrentFanTeam()} için gol!";
        FanGoalOverlay.Visibility = Visibility.Visible;
        try
        {
            var sb = new Microsoft.UI.Xaml.Media.Animation.Storyboard();
            var fade = new Microsoft.UI.Xaml.Media.Animation.DoubleAnimation
            {
                From = 0, To = 1,
                Duration = new Microsoft.UI.Xaml.Duration(TimeSpan.FromMilliseconds(180))
            };
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTarget(fade, FanGoalOverlay);
            Microsoft.UI.Xaml.Media.Animation.Storyboard.SetTargetProperty(fade, "Opacity");
            sb.Children.Add(fade);
            sb.Begin();
        }
        catch { }

        await Task.Delay(1800);
        FanGoalOverlay.Visibility = Visibility.Collapsed;
    }

    private void FanGoalClose_Click(object sender, RoutedEventArgs e)
    {
        FanGoalOverlay.Visibility = Visibility.Collapsed;
    }

    private void FanPanelClose_Click(object sender, RoutedEventArgs e)
    {
        FanPanel.Visibility = Visibility.Collapsed;
        AppSettings.Current.FanPanelOpen = false;
        AppSettings.Save();
    }

    // Eski handlerlar (XAML'den kaldırıldı ama derleme güvenliği)
    private void FanPanelGo_Click(object sender, RoutedEventArgs e) { }
    private void FanPanelRefresh_Click(object sender, RoutedEventArgs e) { try { _fanPanelWebView?.Reload(); } catch { } }
    private void FanPanelUrlBox_KeyDown(object sender, KeyRoutedEventArgs e) { }

    private void MenuUpdate_Click(object sender, RoutedEventArgs e) => CheckUpdatesNow();

    /// <summary>Güncellemeyi denetler; varsa güncelleme penceresini açar.</summary>
    public async void CheckUpdatesNow()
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
            if (info is not null &&
                !string.Equals(info.Tag, AppSettings.Current.SkippedUpdateVersion, StringComparison.OrdinalIgnoreCase))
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
        var panel = new StackPanel { Spacing = 10, MinWidth = 440 };

        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        header.Children.Add(new FontIcon
        {
            Glyph = "\uE895",
            FontSize = 26,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitAccentBrush"],
        });
        header.Children.Add(new StackPanel
        {
            Spacing = 2,
            VerticalAlignment = VerticalAlignment.Center,
            Children =
            {
                new TextBlock { Text = $"Zenit {info.Tag} hazır", FontSize = 20, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold },
                new TextBlock { Text = $"Yüklü sürüm: v{UpdateService.CurrentVersion.ToString(3)}  •  Yeni sürüm: {info.Tag}", Style = CaptionStyle },
            },
        });
        panel.Children.Add(header);

        panel.Children.Add(new TextBlock
        {
            Text = "Güncelleme indirilir, doğrulanır ve kurulur. Kurulumdan sonra Zenit yeniden açılır.",
            Style = CaptionStyle,
            TextWrapping = TextWrapping.Wrap,
        });

        if (!string.IsNullOrWhiteSpace(info.ReleaseNotes))
        {
            panel.Children.Add(new TextBlock { Text = "Yenilikler", Style = SectionStyle, Margin = new Thickness(0, 6, 0, 0) });
            panel.Children.Add(new Border
            {
                Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitCardBrush"],
                BorderBrush = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitDividerBrush"],
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(12),
                Child = new ScrollViewer
                {
                    MaxHeight = 220,
                    Content = new TextBlock
                    {
                        Text = info.ReleaseNotes.Length > 4000 ? info.ReleaseNotes[..4000] + "…" : info.ReleaseNotes,
                        TextWrapping = TextWrapping.Wrap,
                        FontSize = 12,
                        IsTextSelectionEnabled = true,
                    },
                },
            });
        }

        panel.Children.Add(new HyperlinkButton
        {
            Content = "Sürüm sayfasını aç",
            NavigateUri = new Uri($"https://github.com/Lionapp1/Zenit/releases/tag/{info.Tag}"),
            Padding = new Thickness(0),
        });

        var dialog = new ContentDialog
        {
            Title = "Güncelleme",
            Content = new ScrollViewer { Content = panel, MaxHeight = 430 },
            PrimaryButtonText = "Güncelle ve yeniden başlat",
            SecondaryButtonText = "Bu sürümü atla",
            CloseButtonText = "Daha sonra",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        var result = await dialog.ShowAsync();
        if (result == ContentDialogResult.Secondary)
        {
            AppSettings.Current.SkippedUpdateVersion = info.Tag;
            AppSettings.Save();
            ShowToast("Bu sürüm atlandı.", success: true);
            return;
        }

        if (result != ContentDialogResult.Primary)
        {
            return;
        }

        var progressBar = new ProgressBar { IsIndeterminate = true, Maximum = 1, Minimum = 0 };
        var statusText = new TextBlock { Text = "Bağlanılıyor…", Style = CaptionStyle };
        var percentText = new TextBlock { Text = "%0", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Right, Opacity = 0.8 };
        var top = new Grid();
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.Children.Add(statusText);
        Grid.SetColumn(percentText, 1);
        top.Children.Add(percentText);

        var progressPanel = new StackPanel { Spacing = 10, MinWidth = 420 };
        progressPanel.Children.Add(top);
        progressPanel.Children.Add(progressBar);
        progressPanel.Children.Add(new TextBlock { Text = $"Paket: Zenit-Setup ({info.Tag})", Style = CaptionStyle });

        var progressDialog = new ContentDialog
        {
            Title = "Güncelleme indiriliyor",
            Content = progressPanel,
            XamlRoot = XamlRoot,
        };

        _ = progressDialog.ShowAsync();

        var progress = new Progress<double>(value => DispatcherQueue.TryEnqueue(() =>
        {
            var v = Math.Clamp(value, 0, 1);
            progressBar.IsIndeterminate = false;
            progressBar.Value = v;
            percentText.Text = $"%{Math.Round(v * 100)}";
            statusText.Text = v >= 1 ? "İndirme tamamlandı, doğrulanıyor…" : "İndiriliyor…";
        }));

        string setupPath;
        try
        {
            setupPath = await UpdateService.DownloadAsync(info, progress);
        }
        catch (Exception ex)
        {
            progressDialog.Hide();
            var reason = ex is InvalidOperationException ? ex.Message : "İndirme başarısız oldu.";
            await ShowMessageAsync("Güncelleme", reason + "\nİnternet bağlantınızı kontrol edin.");
            return;
        }

        statusText.Text = "Kurulum başlatılıyor…";
        progressDialog.Hide();
        UpdateService.InstallAndRestart(setupPath);
        Application.Current.Exit();
    }

    private static string PermissionKindName(CoreWebView2PermissionKind kind)
    {
        // WebView2 sürümlerinde tüm değerler bulunmayabilir; isimle eşleştir.
        var name = kind.ToString();
        return name switch
        {
            "Microphone" => "microphone",
            "Camera" => "camera",
            "Geolocation" => "geolocation",
            "Notifications" => "notifications",
            "OtherSensors" => "sensors",
            "ClipboardRead" => "clipboard-read",
            "MultipleAutomaticDownloads" => "automatic-downloads",
            "FileReadWrite" => "file-read-write",
            "Autoplay" => "autoplay",
            "LocalFonts" => "local-fonts",
            "MidiSystemExclusiveMessages" => "midi",
            "WindowManagement" => "window-management",
            _ => name.ToLowerInvariant(),
        };
    }

    private async Task TryAutofillPasswordAsync(TabEntry entry, CoreWebView2 core)
    {
        try
        {
            if (!AppSettings.Current.AutofillEnabled || !AppSettings.Current.SavePasswords)
            {
                return;
            }

            var source = core.Source;
            if (string.IsNullOrWhiteSpace(source) || !Uri.TryCreate(source, UriKind.Absolute, out var uri))
            {
                return;
            }

            if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            {
                return;
            }

            var origin = PasswordStore.NormalizeOrigin(uri.GetLeftPart(UriPartial.Authority));
            var matches = PasswordStore.FindForOrigin(origin);
            if (matches.Count == 0)
            {
                return;
            }

            // En son güncellenen/tek kaydı doldur (basit ve güvenli)
            var match = matches[0];
            await Task.Delay(600); // formun DOM'a yerleşmesi için kısa bekleme
            if (core.Source != source)
            {
                return; // başka sayfaya gidilmiş
            }

            var u = JsonSerializer.Serialize(match.Username);
            var p = JsonSerializer.Serialize(match.Password);
            await core.ExecuteScriptAsync($"window.__zenitFillPassword && window.__zenitFillPassword({u},{p});");
        }
        catch
        {
            // Otomatik doldurma başarısız; kritik değil
        }
    }

    private async Task OfferSavePasswordAsync(string origin, string username, string password)
    {
        if (XamlRoot is null)
        {
            return;
        }

        origin = PasswordStore.NormalizeOrigin(origin);
        var existing = PasswordStore.FindForOrigin(origin)
            .FirstOrDefault(x => string.Equals(x.Username, username, StringComparison.Ordinal));

        // Aynı kayıt zaten varsa sorma
        if (!string.IsNullOrEmpty(existing.Username) && existing.Password == password)
        {
            return;
        }

        var host = origin;
        try { host = new Uri(origin).Host; } catch { }

        var panel = new StackPanel { Spacing = 8, MinWidth = 340 };
        panel.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(username)
                ? $"{host} için bu parola kaydedilsin mi?"
                : $"{host} için \"{username}\" parolası kaydedilsin mi?",
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Parola bu cihazda yerel olarak saklanır (Windows DPAPI ile korunur).",
            FontSize = 12,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitSecondaryTextBrush"],
            TextWrapping = TextWrapping.Wrap,
        });

        var dialog = new ContentDialog
        {
            Title = "Parolayı kaydet",
            Content = panel,
            PrimaryButtonText = existing.Username is null ? "Kaydet" : "Güncelle",
            CloseButtonText = "Şimdi değil",
            DefaultButton = ContentDialogButton.Primary,
            XamlRoot = XamlRoot,
        };

        try
        {
            var result = await dialog.ShowAsync();
            if (result == ContentDialogResult.Primary)
            {
                PasswordStore.Save(origin, username, password);
                ShowToast("Parola kaydedildi.");
            }
        }
        catch
        {
            // Aynı anda başka dialog açık
        }
    }

    private async Task<string> ShowPermissionPromptAsync(string origin, string permission)
    {
        if (XamlRoot is null)
        {
            return "ask";
        }

        var host = origin;
        try { host = new Uri(origin).Host; } catch { }

        var panel = new StackPanel { Spacing = 8, MinWidth = 340 };
        panel.Children.Add(new TextBlock
        {
            Text = $"{host} şu izni istiyor:",
            TextWrapping = TextWrapping.Wrap,
        });
        panel.Children.Add(new TextBlock
        {
            Text = PermissionStore.DisplayName(permission),
            FontSize = 18,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
        });
        panel.Children.Add(new TextBlock
        {
            Text = "Kararınız bu site için kaydedilir; Ayarlar > Site izinleri bölümünden değiştirebilirsiniz.",
            FontSize = 12,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitSecondaryTextBrush"],
            TextWrapping = TextWrapping.Wrap,
        });

        var dialog = new ContentDialog
        {
            Title = "Site izni",
            Content = panel,
            PrimaryButtonText = "İzin ver",
            SecondaryButtonText = "Engelle",
            CloseButtonText = "Şimdilik değil",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };

        try
        {
            var result = await dialog.ShowAsync();
            return result switch
            {
                ContentDialogResult.Primary => "allow",
                ContentDialogResult.Secondary => "deny",
                _ => "ask",
            };
        }
        catch
        {
            return "ask";
        }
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

    private async void ShowContextMenu(WebView2 webView, CoreWebView2ContextMenuRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        args.Handled = true;

        try
        {
            var target = args.ContextMenuTarget;
            var flyout = BuildContextMenu(webView, target);

            // WebView2 bağlantı/medya bildirmediyse imlecin altındaki öğeyi kontrol et
            if ((!target.HasLinkUri || !target.HasSourceUri) && !target.IsEditable && !target.HasSelection)
            {
                var detectTask = DetectTargetAtAsync(webView, args.Location.X, args.Location.Y);
                var completed = await Task.WhenAny(detectTask, Task.Delay(250));
                var detected = completed == detectTask ? await detectTask : (Link: string.Empty, Url: string.Empty, Kind: "image");
                var prefix = new List<MenuFlyoutItemBase>();

                if (!target.HasLinkUri && !string.IsNullOrWhiteSpace(detected.Link))
                {
                    prefix.Add(CreateItem("Bağlantıyı aç", Symbol.Link, () => OpenUrl(webView, detected.Link)));
                    prefix.Add(CreateItem("Yeni sekmede aç", Symbol.NewWindow, () => AddTab(detected.Link)));
                    prefix.Add(CreateItem("Arka planda aç", Symbol.OpenWith, () => AddTab(detected.Link, activate: false)));
                    prefix.Add(CreateItem("Bağlantı adresini kopyala", Symbol.Copy, () => CopyText(detected.Link)));
                }

                if (!target.HasSourceUri && !string.IsNullOrWhiteSpace(detected.Url))
                {
                    if (prefix.Count > 0)
                    {
                        prefix.Add(new MenuFlyoutSeparator());
                    }
                    prefix.AddRange(BuildMediaItems(webView, detected.Url, detected.Kind));
                }

                if (prefix.Count > 0)
                {
                    prefix.Add(new MenuFlyoutSeparator());
                    for (var i = prefix.Count - 1; i >= 0; i--)
                    {
                        flyout.Items.Insert(0, prefix[i]);
                    }
                }
            }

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
            try
            {
                var fallback = new MenuFlyout();
                AddPageItems(fallback, webView);
                fallback.Closed += (s, e) => deferral.Complete();
                fallback.ShowAt(webView, new FlyoutShowOptions
                {
                    Position = new Point(args.Location.X, args.Location.Y),
                    ShowMode = FlyoutShowMode.Standard,
                });
            }
            catch
            {
                deferral.Complete();
            }
        }
    }

    private static string KindOf(CoreWebView2ContextMenuTargetKind kind) => kind switch
    {
        CoreWebView2ContextMenuTargetKind.Video => "video",
        CoreWebView2ContextMenuTargetKind.Audio => "audio",
        _ => "image",
    };

    private MenuFlyout BuildContextMenu(WebView2 view, CoreWebView2ContextMenuTarget target)
    {
        var flyout = new MenuFlyout();
        var has = false;

        if (target.HasLinkUri && !string.IsNullOrWhiteSpace(target.LinkUri))
        {
            AddLinkItems(flyout, view, target.LinkUri);
            has = true;
        }

        if (target.HasSourceUri && !string.IsNullOrWhiteSpace(target.SourceUri))
        {
            if (has) flyout.Items.Add(new MenuFlyoutSeparator());
            foreach (var item in BuildMediaItems(view, target.SourceUri, KindOf(target.Kind)))
            {
                flyout.Items.Add(item);
            }
            has = true;
        }

        if (target.HasSelection && !string.IsNullOrEmpty(target.SelectionText))
        {
            if (has) flyout.Items.Add(new MenuFlyoutSeparator());
            // Düzenlenebilir alanda "Kopyala" zaten aşağıda var: tekrar gösterme
            AddSelectionItems(flyout, view, target.SelectionText, includeCopy: !target.IsEditable);
            has = true;
        }

        if (target.IsEditable)
        {
            if (has) flyout.Items.Add(new MenuFlyoutSeparator());
            AddEditItems(flyout, view);
            has = true;
        }

        if (has) flyout.Items.Add(new MenuFlyoutSeparator());
        AddPageItems(flyout, view);
        return flyout;
    }

    private void AddLinkItems(MenuFlyout flyout, WebView2 view, string link)
    {
        flyout.Items.Add(CreateItem("Bağlantıyı aç", Symbol.Link, () => OpenUrl(view, link)));
        flyout.Items.Add(CreateItem("Yeni sekmede aç", Symbol.NewWindow, () => AddTab(link)));
        flyout.Items.Add(CreateItem("Arka planda aç", Symbol.OpenWith, () => AddTab(link, activate: false)));
        flyout.Items.Add(CreateItem("Bağlantı adresini kopyala", Symbol.Copy, () => CopyText(link)));
        flyout.Items.Add(CreateItem("Temiz linki kopyala", Symbol.Clear, () => { CopyText(UrlCleaner.Clean(link)); ShowToast("İzleme parametreleri temizlendi.", success: true); }));
    }

    private List<MenuFlyoutItemBase> BuildMediaItems(WebView2 view, string source, string kind)
    {
        var (openLabel, newTabLabel, downloadLabel, copyLabel) = kind switch
        {
            "video" => ("Videoyu aç", "Videoyu yeni sekmede aç", "Videoyu indir", "Video adresini kopyala"),
            "audio" => ("Sesi aç", "Sesi yeni sekmede aç", "Sesi indir", "Ses adresini kopyala"),
            _ => ("Resmi aç", "Resmi yeni sekmede aç", "Resmi indir", "Resim adresini kopyala"),
        };

        var items = new List<MenuFlyoutItemBase>
        {
            CreateItem(openLabel, Symbol.OpenFile, () => OpenUrl(view, source)),
            CreateItem(newTabLabel, Symbol.NewWindow, () => AddTab(source)),
            CreateItem(downloadLabel, Symbol.Download, () => DownloadMediaAsync(view, source)),
            CreateItem(copyLabel, Symbol.Copy, () => CopyText(source)),
        };

        if (kind == "image")
        {
            items.Add(CreateItem("Resmi panoya kopyala", Symbol.Paste, () => CopyImageToClipboardAsync(view, source)));
        }

        return items;
    }

    private void AddSelectionItems(MenuFlyout flyout, WebView2 view, string selection, bool includeCopy = true)
    {
        if (includeCopy)
        {
            flyout.Items.Add(CreateItem("Kopyala", Symbol.Copy, () => CopyText(selection)));
        }
        // Seçili yabancı metni doğru çevirip doğrudan panoya kopyalar
        flyout.Items.Add(CreateItem("Türkçeye çevir ve kopyala", Symbol.World,
            () => TranslateAndCopyAsync(selection)));
        flyout.Items.Add(CreateItem("Google'da ara", Symbol.Find,
            () => OpenUrl(view, "https://www.google.com/search?q=" + Uri.EscapeDataString(selection))));
        flyout.Items.Add(CreateItem("Google Çeviri'de aç", Symbol.World,
            () => AddTab("https://translate.google.com/?sl=auto&tl=tr&op=translate&text=" + Uri.EscapeDataString(selection))));
    }

    /// <summary>Seçilen metni Türkçeye çevirir ve sonucu panoya kopyalar (zaten Türkçeyse olduğu gibi kopyalar).</summary>
    private async void TranslateAndCopyAsync(string text)
    {
        var source = (text ?? string.Empty).Trim();
        if (source.Length == 0)
        {
            return;
        }

        ShowToast("Çevriliyor…");
        try
        {
            var (translated, language) = await TranslationService.TranslateToTurkishAsync(source);
            if (string.IsNullOrWhiteSpace(translated))
            {
                ShowToast("Çeviri yapılamadı.");
                return;
            }

            var lang = (language ?? string.Empty).Trim().ToLowerInvariant();
            if (lang == "tr" || lang.StartsWith("tr-", StringComparison.Ordinal))
            {
                CopyText(source);
                ShowToast("Metin zaten Türkçe; olduğu gibi panoya kopyalandı.", success: true);
                return;
            }

            CopyText(translated);
            var sourceName = TranslationService.LanguageName(lang);
            var preview = translated.Length > 90 ? translated[..90] + "…" : translated;
            preview = preview.Replace('\n', ' ').Replace('\r', ' ').Trim();
            ShowToast($"{sourceName} → Türkçe çevrildi ve kopyalandı: {preview}", success: true);
        }
        catch
        {
            ShowToast("Çeviri yapılamadı. İnternet bağlantınızı kontrol edin.");
        }
    }

    private void AddEditItems(MenuFlyout flyout, WebView2 view)
    {
        flyout.Items.Add(CreateItem("Kes", Symbol.Cut, () => ExecCommandAsync(view, "cut")));
        flyout.Items.Add(CreateItem("Kopyala", Symbol.Copy, () => ExecCommandAsync(view, "copy")));
        flyout.Items.Add(CreateItem("Yapıştır", Symbol.Paste, () => PasteTextAsync(view)));
        flyout.Items.Add(CreateItem("Tümünü seç", Symbol.SelectAll, () => ExecCommandAsync(view, "selectAll")));
    }

    private void AddPageItems(MenuFlyout flyout, WebView2 view)
    {
        if (view.CanGoBack) flyout.Items.Add(CreateItem("Geri", Symbol.Back, () => { if (view.CanGoBack) view.GoBack(); }));
        if (view.CanGoForward) flyout.Items.Add(CreateItem("İleri", Symbol.Forward, () => { if (view.CanGoForward) view.GoForward(); }));
        flyout.Items.Add(CreateItem("Yenile", Symbol.Refresh, () => view.Reload()));
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Sayfada bul", Symbol.Find, () => ShowFindBar()));
        flyout.Items.Add(CreateItem("Ekran görüntüsü al", new FontIcon { Glyph = "\uE722" }, () => StartCaptureAsync()));
        flyout.Items.Add(CreateItem("Yazdır", Symbol.Print, () => DoPrint()));
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Sayfa adresini kopyala", Symbol.Copy, () => CopyText(GetCurrentUrl())));
        flyout.Items.Add(CreateItem("Temiz adresi kopyala", Symbol.Clear, () => { CopyText(UrlCleaner.Clean(GetCurrentUrl())); ShowToast("İzleme parametreleri temizlendi.", success: true); }));
    }

    private static async void ExecCommandAsync(WebView2 view, string command)
    {
        try
        {
            await view.ExecuteScriptAsync("document.execCommand('" + command + "');");
        }
        catch
        {
            // Komut çalıştırılamadı
        }
    }

    /// <summary>İmleç konumundaki bağlantı ve resim/video/ses öğesini sayfada arar.</summary>
    private static async Task<(string Link, string Url, string Kind)> DetectTargetAtAsync(WebView2 view, double x, double y)
    {
        try
        {
            var cx = x.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var cy = y.ToString(System.Globalization.CultureInfo.InvariantCulture);
            var script =
                "(function(x,y){" +
                "var out={link:'',media:'',mediaKind:''};" +
                "var el=document.elementFromPoint(x,y);" +
                "while(el){" +
                "if(!out.link&&el.tagName==='A'&&el.href){out.link=el.href;}" +
                "if(!out.media){" +
                "if(el.tagName==='IMG'&&el.currentSrc){out.media=el.currentSrc;out.mediaKind='image';}" +
                "else if(el.tagName==='VIDEO'){var v=el.currentSrc||((el.querySelector('source')||{}).src)||'';if(v){out.media=v;out.mediaKind='video';}}" +
                "else if(el.tagName==='AUDIO'){var a=el.currentSrc||((el.querySelector('source')||{}).src)||'';if(a){out.media=a;out.mediaKind='audio';}}" +
                "else{var bg=getComputedStyle(el).backgroundImage||'';" +
                "var m=bg.match(/url\\(['\"]?(.*?)['\"]?\\)/);" +
                "if(m&&m[1]&&m[1].indexOf('data:')!==0){out.media=new URL(m[1],location.href).href;out.mediaKind='image';}}" +
                "}" +
                "el=el.parentElement;" +
                "}" +
                "return JSON.stringify(out);" +
                "})(" + cx + "," + cy + ")";

            var result = await view.ExecuteScriptAsync(script);
            var json = JsonSerializer.Deserialize<string>(result);
            if (string.IsNullOrEmpty(json))
            {
                return (string.Empty, string.Empty, string.Empty);
            }

            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            return (
                root.TryGetProperty("link", out var l) ? l.GetString() ?? string.Empty : string.Empty,
                root.TryGetProperty("media", out var m) ? m.GetString() ?? string.Empty : string.Empty,
                root.TryGetProperty("mediaKind", out var k) ? k.GetString() ?? string.Empty : string.Empty);
        }
        catch
        {
            return (string.Empty, string.Empty, string.Empty);
        }
    }

    private static MenuFlyoutItem CreateItem(string text, Symbol icon, Action action, bool enabled = true)
        => CreateItem(text, new SymbolIcon(icon), action, enabled);

    private static MenuFlyoutItem CreateItem(string text, IconElement icon, Action action, bool enabled = true)
    {
        var item = new MenuFlyoutItem
        {
            Text = text,
            Icon = icon,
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
            Clipboard.Flush();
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
      window.chrome.webview.postMessage({ zenitDownload: true, url: u });
      return 'host';
    } catch(e2) {}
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
            // Betik çalıştırılamadı (ör. JavaScript engelli) - doğrudan uygulama indirsin
            _ = DownloadViaHostAsync(view, url);
        }
    }

    /// <summary>
    /// Sayfa içi indirme (CORS vb.) başarısız olursa dosyayı WebView2 çerezleriyle
    /// ana uygulama indirir ve İndirilenler listesine ekler.
    /// </summary>
    /// <summary>WebView2 çerezleri + referer ile medyayı indirir (CORS engelini aşar).</summary>
    private static async Task<(byte[] Bytes, string MediaType)?> FetchMediaAsync(WebView2 view, string url)
    {
        var core = view.CoreWebView2;
        if (core is null || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        try
        {
            var cookies = await core.CookieManager.GetCookiesAsync(url);
            using var handler = new HttpClientHandler { UseCookies = false };
            using var client = new HttpClient(handler);
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);

            var cookieHeader = string.Join("; ", cookies.Select(c => c.Name + "=" + c.Value));
            if (cookieHeader.Length > 0)
            {
                request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            }
            if (Uri.TryCreate(core.Source, UriKind.Absolute, out var referrer))
            {
                request.Headers.Referrer = referrer;
            }
            if (!string.IsNullOrWhiteSpace(core.Settings.UserAgent))
            {
                request.Headers.TryAddWithoutValidation("User-Agent", core.Settings.UserAgent);
            }

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            var bytes = await response.Content.ReadAsByteArrayAsync();
            return (bytes, response.Content.Headers.ContentType?.MediaType ?? string.Empty);
        }
        catch
        {
            return null;
        }
    }

    private async Task DownloadViaHostAsync(WebView2 view, string url, string? suggestedName = null, string? kind = null)
    {
        var core = view.CoreWebView2;
        if (core is null || !Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            ShowToast("İndirilemedi: geçersiz medya adresi.");
            return;
        }

        var hint = string.IsNullOrWhiteSpace(suggestedName) ? null : suggestedName.Trim();
        var displayName = hint ?? "Medya";

        try
        {
            var cookies = await core.CookieManager.GetCookiesAsync(url);
            using var handler = new HttpClientHandler
            {
                UseCookies = false,
                AutomaticDecompression = DecompressionMethods.All,
            };
            using var client = new HttpClient(handler) { Timeout = TimeSpan.FromMinutes(15) };
            using var request = new HttpRequestMessage(HttpMethod.Get, uri);

            var cookieHeader = string.Join("; ", cookies.Select(c => c.Name + "=" + c.Value));
            if (cookieHeader.Length > 0)
            {
                request.Headers.TryAddWithoutValidation("Cookie", cookieHeader);
            }
            if (Uri.TryCreate(core.Source, UriKind.Absolute, out var referrer))
            {
                request.Headers.Referrer = referrer;
            }
            if (!string.IsNullOrWhiteSpace(core.Settings.UserAgent))
            {
                request.Headers.TryAddWithoutValidation("User-Agent", core.Settings.UserAgent);
            }
            request.Headers.TryAddWithoutValidation("Accept", "image/avif,image/webp,image/apng,video/*,*/*;q=0.8");

            using var response = await client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();

            var mediaType = response.Content.Headers.ContentType?.MediaType ?? string.Empty;
            var name = BuildMediaFileName(hint, uri, mediaType, kind);
            displayName = name;

            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
            Directory.CreateDirectory(folder);
            var finalPath = UniqueDownloadPath(folder, name);
            var tempPath = finalPath + ".crdownload";

            ShowToast("İndiriliyor: " + name);
            DownloadStore.Add(tempPath);

            try
            {
                // Diske akış olarak yaz: büyük videolar belleği şişirmez, liste canlı güncellenir
                await using (var input = await response.Content.ReadAsStreamAsync())
                await using (var output = new FileStream(tempPath, FileMode.Create, FileAccess.Write, FileShare.None, 81920, useAsync: true))
                {
                    await input.CopyToAsync(output, 81920);
                    await output.FlushAsync();
                }

                File.Move(tempPath, finalPath);
                DownloadStore.Replace(tempPath, finalPath);
                ShowToast("İndirme tamamlandı: " + Path.GetFileName(finalPath), success: true);
            }
            catch
            {
                try
                {
                    if (File.Exists(tempPath))
                    {
                        File.Delete(tempPath);
                    }
                }
                catch
                {
                    // Geçici dosya silinemedi
                }

                DownloadStore.Remove(tempPath);
                ShowToast("İndirme başarısız: " + name);
            }
        }
        catch
        {
            ShowToast("İndirme başarısız: " + displayName);
        }
    }

    private static string BuildMediaFileName(string? suggestedName, Uri uri, string mediaType, string? kind)
    {
        var name = suggestedName;
        if (string.IsNullOrWhiteSpace(name))
        {
            try
            {
                name = Uri.UnescapeDataString(Path.GetFileName(uri.LocalPath));
            }
            catch
            {
                name = null;
            }
        }

        name = SanitizeFileName(string.IsNullOrWhiteSpace(name) ? string.Empty : name);
        if (name.Length == 0)
        {
            name = string.Equals(kind, "video", StringComparison.OrdinalIgnoreCase) ? "video" : "medya";
        }

        if (name.Length > 110)
        {
            name = name[..110];
        }

        if (!Path.HasExtension(name))
        {
            var ext = mediaType.ToLowerInvariant() switch
            {
                "image/jpeg" or "image/jpg" => ".jpg",
                "image/png" => ".png",
                "image/gif" => ".gif",
                "image/webp" => ".webp",
                "image/avif" => ".avif",
                "video/mp4" => ".mp4",
                "video/webm" => ".webm",
                "video/quicktime" => ".mov",
                "audio/mpeg" => ".mp3",
                "audio/mp4" => ".m4a",
                "audio/aac" => ".aac",
                "audio/ogg" => ".ogg",
                _ => string.Equals(kind, "video", StringComparison.OrdinalIgnoreCase) ? ".mp4"
                    : string.Equals(kind, "audio", StringComparison.OrdinalIgnoreCase) ? ".mp3" : ".jpg",
            };
            name += ext;
        }

        return name;
    }

    private static string UniqueDownloadPath(string folder, string name)
    {
        var path = Path.Combine(folder, name);
        var index = 1;
        while (File.Exists(path))
        {
            path = Path.Combine(
                folder,
                Path.GetFileNameWithoutExtension(name) + " (" + index++ + ")" + Path.GetExtension(name));
        }

        return path;
    }

    /// <summary>Resmi panoya bitmap olarak kopyalar (çerezli indirme + PNG kodlama).</summary>
    private async void CopyImageToClipboardAsync(WebView2 view, string url)
    {
        var fetched = await FetchMediaAsync(view, url);
        if (fetched is not { } media)
        {
            await ShowMessageAsync("Kopyala", "Resim kopyalanamadı.");
            return;
        }

        try
        {
            using var input = new InMemoryRandomAccessStream();
            await WriteBytesAsync(input, media.Bytes);
            var decoder = await BitmapDecoder.CreateAsync(input);
            var bitmap = await decoder.GetSoftwareBitmapAsync();

            var output = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, output);
            encoder.SetSoftwareBitmap(bitmap);
            await encoder.FlushAsync();
            output.Seek(0);

            var package = new DataPackage();
            package.SetBitmap(RandomAccessStreamReference.CreateFromStream(output));
            Clipboard.SetContent(package);
            Clipboard.Flush();

            // Pano verisi kullanılana kadar akışı canlı tut
            var previous = _clipboardStream;
            _clipboardStream = output;
            previous?.Dispose();

            ShowToast("Resim panoya kopyalandı", success: true);
        }
        catch
        {
            await ShowMessageAsync("Kopyala", "Resim panoya kopyalanamadı.");
        }
    }

    // ----- Ekran görüntüsü (bölge seçimi) -----

    /// <summary>Aktif sayfanın görünümünü yakalar ve bölge seçim katmanını açar.</summary>
    private async void StartCaptureAsync()
    {
        var view = ActiveView;
        var core = view?.CoreWebView2;
        if (view is null || core is null)
        {
            return;
        }

        CloseInternalSheet();

        try
        {
            var bytes = await CaptureScreenshotBytesAsync(core);
            if (bytes is null)
            {
                await ShowMessageAsync("Ekran görüntüsü", "Sayfa yakalanamadı. Sayfa tamamen yüklenince tekrar deneyin.");
                return;
            }

            _capturePng = bytes;

            // Görüntüyü geçici dosyadan yükle (en uyumlu yol)
            var tempPath = Path.Combine(Path.GetTempPath(), "zenit-capture-" + DateTime.Now.Ticks + ".png");
            await File.WriteAllBytesAsync(tempPath, bytes);
            _captureTempPath = tempPath;

            var width = WebViewHost.ActualWidth;
            var height = WebViewHost.ActualHeight;

            CaptureImage.Source = new BitmapImage(new Uri(tempPath));
            CaptureImage.Width = width;
            CaptureImage.Height = height;
            CaptureCanvas.Width = width;
            CaptureCanvas.Height = height;

            _captureSelection = default;
            CaptureHintText.Text = "Bölge seçmek için sürükleyin · Sağ tık ile vazgeç";
            UpdateCaptureVisuals(_captureSelection);
            CaptureActions.Visibility = Visibility.Collapsed;
            CaptureHint.Visibility = Visibility.Visible;
            CaptureOverlay.Visibility = Visibility.Visible;
            WebViewHost.IsHitTestVisible = false;
        }
        catch
        {
            await ShowMessageAsync("Ekran görüntüsü", "Ekran görüntüsü alınamadı.");
        }
    }

    /// <summary>Sayfayı yakalar: önce CapturePreviewAsync, olmazsa DevTools Page.captureScreenshot.</summary>
    private static async Task<byte[]?> CaptureScreenshotBytesAsync(CoreWebView2 core)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
            var bytes = await ReadAllBytesAsync(stream);
            if (bytes.Length > 0)
            {
                return bytes;
            }
        }
        catch
        {
            // Aşağıdaki yöntem denenecek
        }

        try
        {
            var json = await core.CallDevToolsProtocolMethodAsync("Page.captureScreenshot", "{\"format\":\"png\"}");
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("data", out var data))
            {
                return Convert.FromBase64String(data.GetString() ?? string.Empty);
            }
        }
        catch
        {
            // Yakalanamadı
        }

        return null;
    }

    private void MenuScreenshot_Click(object sender, RoutedEventArgs e) => StartCaptureAsync();

    private void CaptureCanvas_PointerPressed(object sender, PointerRoutedEventArgs e)
    {
        var current = e.GetCurrentPoint(CaptureCanvas);
        if (current.Properties.IsRightButtonPressed)
        {
            HideCaptureOverlay();
            return;
        }

        var point = current.Position;
        _captureStart = point;
        CaptureHint.Visibility = Visibility.Collapsed;
        _captureSelection = new Rect(point.X, point.Y, 0, 0);
        CaptureActions.Visibility = Visibility.Collapsed;
        CaptureCanvas.CapturePointer(e.Pointer);
        UpdateCaptureVisuals(_captureSelection);
    }

    private void CaptureCanvas_PointerMoved(object sender, PointerRoutedEventArgs e)
    {
        var point = e.GetCurrentPoint(CaptureCanvas);
        if (!point.Properties.IsLeftButtonPressed && !e.Pointer.IsInContact)
        {
            return;
        }

        _captureSelection = NormalizeRect(_captureStart, point.Position);
        UpdateCaptureVisuals(_captureSelection);
    }

    private void CaptureCanvas_PointerReleased(object sender, PointerRoutedEventArgs e)
    {
        CaptureCanvas.ReleasePointerCapture(e.Pointer);
        if (_captureSelection.Width >= 4 && _captureSelection.Height >= 4)
        {
            CaptureActions.Visibility = Visibility.Visible;
        }
    }

    private static Rect NormalizeRect(Point a, Point b) => new(
        Math.Min(a.X, b.X),
        Math.Min(a.Y, b.Y),
        Math.Abs(a.X - b.X),
        Math.Abs(a.Y - b.Y));

    /// <summary>Seçim dikdörtgenini ve dışındaki karartmayı günceller.</summary>
    private void UpdateCaptureVisuals(Rect selection)
    {
        var width = CaptureCanvas.Width;
        var height = CaptureCanvas.Height;

        Canvas.SetLeft(CaptureSelection, selection.X);
        Canvas.SetTop(CaptureSelection, selection.Y);
        CaptureSelection.Width = selection.Width;
        CaptureSelection.Height = selection.Height;
        CaptureSelection.Visibility = selection.Width > 0 && selection.Height > 0
            ? Visibility.Visible
            : Visibility.Collapsed;

        CaptureHintText.Text = selection.Width > 0 && selection.Height > 0
            ? $"{Math.Round(selection.Width)} × {Math.Round(selection.Height)} · Sağ tık ile vazgeç"
            : "Bölge seçmek için sürükleyin · Sağ tık ile vazgeç";

        SetRect(CaptureDimTop, 0, 0, width, selection.Y);
        SetRect(CaptureDimBottom, 0, selection.Y + selection.Height, width, height - (selection.Y + selection.Height));
        SetRect(CaptureDimLeft, 0, selection.Y, selection.X, selection.Height);
        SetRect(CaptureDimRight, selection.X + selection.Width, selection.Y, width - (selection.X + selection.Width), selection.Height);
    }

    private static void SetRect(FrameworkElement element, double x, double y, double width, double height)
    {
        Canvas.SetLeft(element, x);
        Canvas.SetTop(element, y);
        element.Width = Math.Max(0, width);
        element.Height = Math.Max(0, height);
    }

    private void HideCaptureOverlay()
    {
        if (CaptureOverlay.Visibility != Visibility.Visible)
        {
            return;
        }

        CaptureOverlay.Visibility = Visibility.Collapsed;
        CaptureImage.Source = null;
        _capturePng = null;
        _captureSelection = default;
        WebViewHost.IsHitTestVisible = InternalOverlay.Visibility != Visibility.Visible;

        if (_captureTempPath is { } tempPath)
        {
            _captureTempPath = null;
            try { File.Delete(tempPath); } catch { }
        }
    }

    private void CaptureCancel_Click(object sender, RoutedEventArgs e) => HideCaptureOverlay();

    private void CaptureFull_Click(object sender, RoutedEventArgs e)
    {
        _captureSelection = new Rect(0, 0, CaptureCanvas.Width, CaptureCanvas.Height);
        UpdateCaptureVisuals(_captureSelection);
        CaptureActions.Visibility = Visibility.Visible;
    }

    private async void CaptureCopy_Click(object sender, RoutedEventArgs e)
    {
        var bitmap = await CreateCroppedBitmapAsync();
        if (bitmap is null)
        {
            return;
        }

        try
        {
            using (bitmap)
            {
                var stream = new InMemoryRandomAccessStream();
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                encoder.SetSoftwareBitmap(bitmap);
                await encoder.FlushAsync();
                stream.Seek(0);

                var package = new DataPackage();
                package.SetBitmap(RandomAccessStreamReference.CreateFromStream(stream));
                Clipboard.SetContent(package);
                Clipboard.Flush();

                // Pano verisi kullanılana kadar akışı canlı tut; önceki akış artık gerekmiyor
                var previous = _clipboardStream;
                _clipboardStream = stream;
                previous?.Dispose();

                ShowToast("Ekran görüntüsü panoya kopyalandı", success: true);
            }
        }
        catch
        {
            // Panoya kopyalanamadı
        }

        HideCaptureOverlay();
    }

    private async void CaptureSave_Click(object sender, RoutedEventArgs e)
    {
        var bitmap = await CreateCroppedBitmapAsync();
        if (bitmap is null)
        {
            return;
        }

        try
        {
            using (bitmap)
            {
                var folderPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
                Directory.CreateDirectory(folderPath);
                var folder = await StorageFolder.GetFolderFromPathAsync(folderPath);
                var file = await folder.CreateFileAsync(
                    "Zenit-Ekran-" + DateTime.Now.ToString("yyyyMMdd-HHmmss") + ".png",
                    CreationCollisionOption.GenerateUniqueName);

                using var stream = await file.OpenAsync(FileAccessMode.ReadWrite);
                var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
                encoder.SetSoftwareBitmap(bitmap);
                await encoder.FlushAsync();

                DownloadStore.Add(file.Path);
                ShowToast("Ekran görüntüsü kaydedildi: " + file.Name, success: true);
            }
        }
        catch
        {
            // Kaydedilemedi
        }

        HideCaptureOverlay();
    }

    /// <summary>Seçilen bölgeyi görüntü piksel ölçeğine çevirip kırpar.</summary>
    private async Task<SoftwareBitmap?> CreateCroppedBitmapAsync()
    {
        if (_capturePng is null || _captureSelection.Width < 1 || _captureSelection.Height < 1)
        {
            return null;
        }

        try
        {
            using var source = new InMemoryRandomAccessStream();
            await WriteBytesAsync(source, _capturePng);
            var decoder = await BitmapDecoder.CreateAsync(source);

            // Seçim DIP cinsinden; yakalanan görüntü fiziksel piksel olabilir (DPI ölçeği)
            var scaleX = decoder.PixelWidth / Math.Max(1, CaptureCanvas.Width);
            var scaleY = decoder.PixelHeight / Math.Max(1, CaptureCanvas.Height);

            var x = (uint)Math.Clamp(Math.Round(_captureSelection.X * scaleX), 0.0, decoder.PixelWidth - 1.0);
            var y = (uint)Math.Clamp(Math.Round(_captureSelection.Y * scaleY), 0.0, decoder.PixelHeight - 1.0);
            var width = (uint)Math.Clamp(Math.Round(_captureSelection.Width * scaleX), 1.0, (double)(decoder.PixelWidth - x));
            var height = (uint)Math.Clamp(Math.Round(_captureSelection.Height * scaleY), 1.0, (double)(decoder.PixelHeight - y));

            var transform = new BitmapTransform
            {
                Bounds = new BitmapBounds { X = x, Y = y, Width = width, Height = height },
            };

            return await decoder.GetSoftwareBitmapAsync(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                transform,
                ExifOrientationMode.IgnoreExifOrientation,
                ColorManagementMode.DoNotColorManage);
        }
        catch
        {
            return null;
        }
    }

    private static async Task<byte[]> ReadAllBytesAsync(IRandomAccessStream stream)
    {
        var size = (uint)stream.Size;
        using var reader = new DataReader(stream.GetInputStreamAt(0));
        await reader.LoadAsync(size);
        var bytes = new byte[size];
        reader.ReadBytes(bytes);
        return bytes;
    }

    private static async Task WriteBytesAsync(IRandomAccessStream stream, byte[] bytes)
    {
        using var writer = new DataWriter(stream.GetOutputStreamAt(0));
        writer.WriteBytes(bytes);
        await writer.StoreAsync();
        await writer.FlushAsync();
        writer.DetachStream();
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
