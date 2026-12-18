using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Windows.Foundation;
using Windows.System;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Tarayici;

/// <summary>
/// The main content page displayed inside the application window.
/// It hosts a WebView2 control with a native toolbar (back/forward/reload/home),
/// an address bar and a status line.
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
    }

    private void BtnGeri_Click(object sender, RoutedEventArgs e) => BrowserView.GoBack();

    private void BtnIleri_Click(object sender, RoutedEventArgs e) => BrowserView.GoForward();

    private void BtnYenile_Click(object sender, RoutedEventArgs e) => BrowserView.Refresh();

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
}
