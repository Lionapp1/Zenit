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
/// It hosts a WebView2 control with a native toolbar (back/forward/reload/stop/home),
/// an address bar and an icon-based right-click menu.
/// </summary>
public sealed partial class MainPage : Page
{
    private const string DefaultUrl = "https://www.google.com";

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
        core.NavigationCompleted += (s, e) => SyncBrowserState();
        core.ContextMenuRequested += BrowserView_CoreWebView2_ContextMenuRequested;

        BrowserView.Source = new Uri(DefaultUrl);
    }

    // ----- Araç çubuğu -----

    private void BtnGeri_Click(object sender, RoutedEventArgs e) => BrowserView.GoBack();

    private void BtnIleri_Click(object sender, RoutedEventArgs e) => BrowserView.GoForward();

    private void BtnYenile_Click(object sender, RoutedEventArgs e) => BrowserView.Reload();

    private void BtnDur_Click(object sender, RoutedEventArgs e) => StopWeb();

    private void BtnAnaSayfa_Click(object sender, RoutedEventArgs e) => BrowserView.Source = new Uri(DefaultUrl);

    private void BtnGit_Click(object sender, RoutedEventArgs e) => NavigateTo(AddressBar.Text);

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

        BrowserView.Source = new Uri(text);
    }

    /// <summary>Adres çubuğunu ve gezinme butonlarını güncel sayfaya göre eşitler.</summary>
    private void SyncBrowserState()
    {
        AddressBar.Text = BrowserView.Source?.ToString() ?? string.Empty;
        BtnGeri.IsEnabled = BrowserView.CanGoBack;
        BtnIleri.IsEnabled = BrowserView.CanGoForward;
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

    // ----- Sağ tık menüsü (ikonlu, tarayıcı stili) -----

    private void BrowserView_CoreWebView2_ContextMenuRequested(object sender, CoreWebView2ContextMenuRequestedEventArgs args)
    {
        var deferral = args.GetDeferral();
        args.Handled = true;

        var flyout = BuildContextMenu();
        flyout.Closed += (s, e) => deferral.Complete();

        var position = args.Location;
        flyout.ShowAt(BrowserView, new FlyoutShowOptions
        {
            Position = new Point(position.X, position.Y),
            ShowMode = FlyoutShowMode.Standard,
        });
    }

    private MenuFlyout BuildContextMenu()
    {
        var flyout = new MenuFlyout();

        flyout.Items.Add(CreateItem("Yenile", Symbol.Refresh, () => BrowserView.Reload()));
        flyout.Items.Add(CreateItem("Geri", Symbol.Back, () => BrowserView.GoBack(), BrowserView.CanGoBack));
        flyout.Items.Add(CreateItem("İleri", Symbol.Forward, () => BrowserView.GoForward(), BrowserView.CanGoForward));
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Ana Sayfa", Symbol.Home, () => BrowserView.Source = new Uri(DefaultUrl)));
        flyout.Items.Add(CreateItem("Dur", Symbol.Stop, StopWeb));
        flyout.Items.Add(new MenuFlyoutSeparator());
        flyout.Items.Add(CreateItem("Adresi Kopyala", Symbol.Copy, CopyCurrentUrl));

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

    private void CopyCurrentUrl()
    {
        var package = new DataPackage();
        package.SetText(BrowserView.Source?.ToString() ?? string.Empty);
        Clipboard.SetContent(package);
    }
}
