using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Zenit;

/// <summary>Dahili sayfalarda ortak kullanılan küçük UI parçaları.</summary>
internal static class InternalUi
{
    public static Brush SecondaryText => (Brush)Application.Current.Resources["ZenitSecondaryTextBrush"];

    public static Brush RowDivider => (Brush)Application.Current.Resources["ZenitRowDividerBrush"];

    public static Border Divider() => new()
    {
        Height = 1,
        Background = RowDivider,
        Margin = new Thickness(16, 0, 16, 0),
    };

    /// <summary>Eklenti adı + kimliği solda, aç/kapat anahtarı sağda olan satır.</summary>
    public static Grid ExtensionRow(ExtensionInfo ext)
    {
        var row = new Grid
        {
            Padding = new Thickness(16, 12, 16, 12),
            ColumnSpacing = 16,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock { Text = ext.Name, FontWeight = FontWeights.SemiBold });
        text.Children.Add(new TextBlock { Text = ext.Id, FontSize = 12, Foreground = SecondaryText });

        var toggle = new ToggleSwitch
        {
            IsOn = ExtensionService.IsEnabled(ext.Id),
            OnContent = "Açık",
            OffContent = "Kapalı",
            VerticalAlignment = VerticalAlignment.Center,
            Tag = ext.Id,
        };
        Grid.SetColumn(toggle, 1);

        row.Children.Add(text);
        row.Children.Add(toggle);
        return row;
    }
}
