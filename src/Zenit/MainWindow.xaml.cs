using Microsoft.UI.Xaml;

// To learn more about WinUI, the WinUI project structure,
// and more about our project templates, see: http://aka.ms/winui-project-info.

namespace Zenit;

/// <summary>
/// The application window. This hosts a Frame that displays pages. Add your
/// UI and logic to MainPage.xaml / MainPage.xaml.cs instead of here so you
/// can use Frame features such as navigation events and the Loaded lifecycle.
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new Windows.Graphics.SizeInt32(1100, 720));

        // Açılışta tam ekran (maximize)
        if (AppWindow.Presenter is Microsoft.UI.Windowing.OverlappedPresenter presenter)
        {
            presenter.Maximize();
        }

        ApplyAppearance();

        // Bekleyen geçmiş kayıtlarını kapanmadan önce diske yaz
        Closed += (s, e) => HistoryStore.Flush();

        // Navigate the root frame to the main page on startup.
        RootFrame.Navigate(typeof(MainPage));
    }

    /// <summary>Görünüm ayarlarını pencereye uygular: buzlu cam ve sayfa zemini.</summary>
    public void ApplyAppearance()
    {
        try
        {
            if (AppSettings.Current.UseGlass)
            {
                SystemBackdrop = new Microsoft.UI.Xaml.Media.DesktopAcrylicBackdrop();
                RootGrid.Background = null;
            }
            else
            {
                SystemBackdrop = null;
                RootGrid.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitPageBackgroundBrush"];
            }
        }
        catch
        {
            // Arka plan efekti desteklenmiyorsa sayfa zemini kullanılır
            RootGrid.Background = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitPageBackgroundBrush"];
        }
    }
}
