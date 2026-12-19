using Microsoft.UI.Xaml.Controls;

namespace Zenit;

public sealed partial class AboutPage : Page
{
    public AboutPage()
    {
        InitializeComponent();
        VersionText.Text = "Sürüm v" + UpdateService.CurrentVersion.ToString(3);
    }
}
