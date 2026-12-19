using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System.Linq;

namespace Zenit;

public sealed partial class ExtensionsPage : Page
{
    public ExtensionsPage()
    {
        InitializeComponent();
        Load();
    }

    private void Load()
    {
        ExtensionsPanel.Children.Clear();
        var first = true;
        foreach (var ext in ExtensionService.Discover())
        {
            if (!first)
            {
                ExtensionsPanel.Children.Add(InternalUi.Divider());
            }
            first = false;
            ExtensionsPanel.Children.Add(InternalUi.ExtensionRow(ext));
        }

        if (first)
        {
            ExtensionsPanel.Children.Add(new TextBlock
            {
                Text = "Yüklü eklenti yok.",
                Margin = new Thickness(16, 12, 16, 12),
                Foreground = InternalUi.SecondaryText,
            });
        }
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        foreach (var toggle in ExtensionsPanel.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<ToggleSwitch>()))
        {
            if (toggle.Tag is string id)
            {
                AppSettings.Current.Extensions[id] = toggle.IsOn;
            }
        }
        AppSettings.Save();
        SavedText.Text = "Kaydedildi.";
    }
}
