using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;
using Microsoft.Web.WebView2.Core;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Tarayici;

/// <summary>
/// The main content page displayed inside the application window.
/// It hosts a WebView2 control with a native toolbar (back/forward/reload/home,
/// stop), an address bar and a status line.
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
        BrowserView.Source = new Uri(DefaultUrl);

        // Sağ tık (bağlam) menüsü: tarayıcı stili öğelerle özelleştirilmiş
        BrowserView.CoreWebView2.ContextMenuRequested += BrowserView_CoreWebView2_ContextMenuRequested;
    }

    // ----- Alt çubuk butonları -----

    private void BtnDur_Click(object sender, RoutedEventArgs e) => StopWebAsync();

    private void BtnGeri_Click(object sender, RoutedEventArgs e) => BrowserView.GoBack();

    private void BtnIleri_Click(object sender, RoutedEventArgs e) => BrowserView.GoForward();

    private void BtnYenile_Click(object sender, RoutedEventArgs e) => BrowserView.Reload();

    private void BtnAnaSayfa_Click(object sender, RoutedEventArgs e) => BrowserView.Source = new Uri(DefaultUrl);

    private void BtnGit_Click(object sender, RoutedEventArgs e) => NavigateTo(AddressBar.Text);

    private void AddressBar_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter)
        {
            NavigateTo(AddressBar.Text);
        }
    }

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

    // ----- Dur (çalışmayı durdur) -----

    private async void StopWebAsync()
    {
        try
        {
            // Geçerli bir belge varsa çalışmayı durdurur
            await BrowserView.ExecuteScriptAsync("window.stop();");
        }
        catch
        {
            // WebView henüz hazır değil
        }
    }

    // ----- Sağ tık menüsü (tarayıcı stili) -----

    private void BrowserView_CoreWebView2_ContextMenuRequested(object sender, CoreWebView2ContextMenuRequestedEventArgs args)
    {
        var menuList = args.MenuItems;

        // Varsayılan WebView2 öğelerini kaldır
        for (int i = menuList.Count - 1; i >= 0; i--)
        {
            menuList.RemoveAt(i);
        }

        var env = BrowserView.CoreWebView2.Environment;

        // Yenile
        var reloadItem = env.CreateContextMenuItem("Yenile", null, CoreWebView2ContextMenuItemKind.Command);
        reloadItem.CustomItemSelected += (s, e) => BrowserView.Reload();
        menuList.Insert(menuList.Count, reloadItem);

        // Geri
        var backItem = env.CreateContextMenuItem("Geri", null, CoreWebView2ContextMenuItemKind.Command);
        backItem.IsEnabled = BrowserView.CanGoBack;
        backItem.CustomItemSelected += (s, e) => BrowserView.GoBack();
        menuList.Insert(menuList.Count, backItem);

        // İleri
        var forwardItem = env.CreateContextMenuItem("İleri", null, CoreWebView2ContextMenuItemKind.Command);
        forwardItem.IsEnabled = BrowserView.CanGoForward;
        forwardItem.CustomItemSelected += (s, e) => BrowserView.GoForward();
        menuList.Insert(menuList.Count, forwardItem);

        // Ana Sayfa
        var homeItem = env.CreateContextMenuItem("Ana Sayfa", null, CoreWebView2ContextMenuItemKind.Command);
        homeItem.CustomItemSelected += (s, e) => BrowserView.Source = new Uri(DefaultUrl);
        menuList.Insert(menuList.Count, homeItem);

        // Dur
        var stopItem = env.CreateContextMenuItem("Dur", null, CoreWebView2ContextMenuItemKind.Command);
        stopItem.CustomItemSelected += (s, e) => StopWebAsync();
        menuList.Insert(menuList.Count, stopItem);
    }
}
