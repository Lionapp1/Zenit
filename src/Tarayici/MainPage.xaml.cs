using System;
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
/// It hosts a WebView2 control with a toolbar (back/forward/reload/stop/home),
/// an address bar and an icon-based, context-aware right-click menu.
/// </summary>
public sealed partial class MainPage : Page
{
    private const string DefaultUrl = "https://www.google.com";

    private bool _isLoading;

    public MainPage()
    {
        InitializeComponent();
        InitializeWebViewAsync();
    }

    private async void InitializeWebViewAsync()
    {
        await BrowserView.EnsureCoreWebView2Async();

        var core = BrowserView.CoreWebView2;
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

        BrowserView.Source = new Uri(DefaultUrl);
    }

    // ----- Araç çubuğu -----

    private void BtnGeri_Click(object sender, RoutedEventArgs e) => BrowserView.GoBack();

    private void BtnIleri_Click(object sender, RoutedEventArgs e) => BrowserView.GoForward();

    private void BtnYenile_Click(object sender, RoutedEventArgs e) => BrowserView.Reload();

    private void BtnDur_Click(object sender, RoutedEventArgs e) => StopWeb();

    private void BtnAnaSayfa_Click(object sender, RoutedEventArgs e) => BrowserView.Source = new Uri(DefaultUrl);

    private void AddressBar_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            NavigateTo(AddressBar.Text);
        }
    }

    private void AddressBar_GotFocus(object sender, RoutedEventArgs e) => AddressBar.SelectAll();

    private void NavigateTo(string urlText)
    {
        var text = (urlText ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(text))
        {
            return;
        }

        if (!text.Contains("://"))
        {
            text = "https://" + text;
        }

        if (Uri.TryCreate(text, UriKind.Absolute, out var uri))
        {
            BrowserView.Source = uri;
        }
    }

    /// <summary>Adres çubuğunu ve araç çubuğu butonlarını güncel duruma göre eşitler.</summary>
    private void SyncBrowserState()
    {
        AddressBar.Text = BrowserView.CoreWebView2?.Source ?? BrowserView.Source?.ToString() ?? string.Empty;
        BtnGeri.IsEnabled = BrowserView.CanGoBack;
        BtnIleri.IsEnabled = BrowserView.CanGoForward;
        BtnYenile.IsEnabled = !_isLoading;
        BtnDur.IsEnabled = _isLoading;
    }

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
        flyout.Items.Add(CreateItem("Ana Sayfa", Symbol.Home, () => BrowserView.Source = new Uri(DefaultUrl)));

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

    private void CopyCurrentUrl() => CopyText(BrowserView.CoreWebView2?.Source ?? BrowserView.Source?.ToString() ?? string.Empty);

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
