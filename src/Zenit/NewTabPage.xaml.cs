using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace Zenit;

public sealed partial class NewTabPage : Page
{
    public NewTabPage() { InitializeComponent(); }
    private void OpenGoogle_Click(object sender, RoutedEventArgs e) => MainPage.Current?.NavigateTo("https://www.google.com");
    private void OpenYouTube_Click(object sender, RoutedEventArgs e) => MainPage.Current?.NavigateTo("https://www.youtube.com");
    private void OpenInstagram_Click(object sender, RoutedEventArgs e) => MainPage.Current?.NavigateTo("https://www.instagram.com");
    private void OpenX_Click(object sender, RoutedEventArgs e) => MainPage.Current?.NavigateTo("https://x.com");
}
