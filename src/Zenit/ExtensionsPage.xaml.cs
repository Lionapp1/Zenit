using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace Zenit;

public sealed partial class ExtensionsPage : Page
{
    public ExtensionsPage()
    {
        InitializeComponent();
        Load();
        // Sayfa onbellege alindigi icin her acilista guncel durumu yansit
        Loaded += (s, e) => Load();
    }

    private void Load()
    {
        ExtensionsPanel.Children.Clear();
        foreach (var ext in ExtensionService.Discover())
        {
            ExtensionsPanel.Children.Add(ExtensionCard(ext));
        }

        if (ExtensionsPanel.Children.Count == 0)
        {
            ExtensionsPanel.Children.Add(new Border
            {
                Padding = new Thickness(20),
                Child = new TextBlock
                {
                    Text = "Yüklü eklenti yok.",
                    Foreground = InternalUi.SecondaryText,
                },
            });
        }
    }

    private static Border ExtensionCard(ExtensionInfo ext)
    {
        var card = new Border { Padding = new Thickness(16) };
        card.Style = (Style)Application.Current.Resources["ZenitCardStyle"];

        var grid = new Grid { ColumnSpacing = 14 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var iconBox = new Border
        {
            Width = 40,
            Height = 40,
            CornerRadius = new CornerRadius(10),
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Windows.UI.Color.FromArgb(255, 238, 244, 255)),
            Child = new FontIcon
            {
                Glyph = "\uEA86",
                FontSize = 18,
                Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitAccentBrush"],
            },
        };
        Grid.SetColumn(iconBox, 0);

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = ext.Name, FontWeight = FontWeights.SemiBold });
        text.Children.Add(new TextBlock
        {
            Text = ext.Id,
            FontSize = 12,
            Foreground = InternalUi.SecondaryText,
        });
        Grid.SetColumn(text, 1);

        var toggle = new ToggleSwitch
        {
            IsOn = ExtensionService.IsEnabled(ext.Id),
            OnContent = "Açık",
            OffContent = "Kapalı",
            VerticalAlignment = VerticalAlignment.Center,
            Tag = ext.Id,
        };
        Grid.SetColumn(toggle, 2);

        grid.Children.Add(iconBox);
        grid.Children.Add(text);
        grid.Children.Add(toggle);
        card.Child = grid;
        return card;
    }

    private void Save_Click(object sender, RoutedEventArgs e)
    {
        foreach (var toggle in ExtensionsPanel.Children.OfType<Border>()
                     .Select(b => b.Child).OfType<Grid>()
                     .SelectMany(g => g.Children.OfType<ToggleSwitch>()))
        {
            if (toggle.Tag is string id)
            {
                AppSettings.Current.Extensions[id] = toggle.IsOn;
            }
        }
        AppSettings.Save();
        MainPage.Current?.ApplyExtensionStates();
        SavedText.Text = "Kaydedildi.";
    }

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        var folder = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Zenit",
            "Extensions");
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo { FileName = "explorer.exe", Arguments = "\"" + folder + "\"", UseShellExecute = true });
        }
        catch
        {
            // Klasör açılamadı
        }
    }
}
