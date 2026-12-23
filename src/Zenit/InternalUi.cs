using Microsoft.UI;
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
    public static Brush Accent => (Brush)Application.Current.Resources["ZenitAccentBrush"];
    public static Brush AccentSoft => (Brush)Application.Current.Resources["ZenitAccentSoftBrush"];
    public static Brush Card => (Brush)Application.Current.Resources["ZenitCardBrush"];

    public static Border Divider() => new()
    {
        Height = 1,
        Background = RowDivider,
        Margin = new Thickness(16, 0, 16, 0),
    };

    /// <summary>Yumuşak renkli zemin içinde ortalanmış ikon (satır ve boş durumlar için ortak).</summary>
    public static Border IconTile(string glyph, double size = 32, double iconSize = 15) => new()
    {
        Width = size,
        Height = size,
        CornerRadius = new CornerRadius(size * 0.28),
        Background = AccentSoft,
        VerticalAlignment = VerticalAlignment.Center,
        Child = new FontIcon
        {
            Glyph = glyph,
            FontSize = iconSize,
            Foreground = Accent,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    /// <summary>Sade, çerçevesiz ikon düğmesi (satır silme vb.).</summary>
    public static Button GhostIconButton(string glyph, double size = 28, double iconSize = 12) => new()
    {
        Width = size,
        Height = size,
        MinWidth = 0,
        Padding = new Thickness(0),
        Background = new SolidColorBrush(Colors.Transparent),
        BorderThickness = new Thickness(0),
        CornerRadius = new CornerRadius(size / 2),
        VerticalAlignment = VerticalAlignment.Center,
        Content = new FontIcon
        {
            Glyph = glyph,
            FontSize = iconSize,
            Foreground = SecondaryText,
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        },
    };

    /// <summary>Satır içi başlık + açıklama yığını.</summary>
    public static StackPanel TextBlockStack(string title, string subtitle, bool subtitleWrap = false)
    {
        var panel = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        panel.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold });
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            panel.Children.Add(new TextBlock
            {
                Text = subtitle,
                FontSize = 12,
                Foreground = SecondaryText,
                TextTrimming = subtitleWrap ? TextTrimming.None : TextTrimming.CharacterEllipsis,
                TextWrapping = subtitleWrap ? TextWrapping.Wrap : TextWrapping.NoWrap,
                MaxLines = subtitleWrap ? 3 : 1,
            });
        }
        return panel;
    }

    /// <summary>Eklenti durum satırı (geriye dönük uyumluluk için).</summary>
    public static Grid ExtensionRow(ExtensionInfo ext)
    {
        var row = new Grid
        {
            Padding = new Thickness(16, 10, 16, 10),
            ColumnSpacing = 12,
            MinHeight = 60,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = TextBlockStack(ext.Name, ext.Id, subtitleWrap: false);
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

        row.Children.Add(IconTile("\uEA86", 36, 16));
        row.Children.Add(text);
        row.Children.Add(toggle);
        return row;
    }
}
