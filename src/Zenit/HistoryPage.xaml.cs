using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;

namespace Zenit;

public sealed partial class HistoryPage : Page
{
    public HistoryPage()
    {
        InitializeComponent();
        Loaded += (s, e) =>
        {
            HistoryStore.Changed += Refresh;
            Refresh();
        };
        Unloaded += (s, e) => HistoryStore.Changed -= Refresh;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void Refresh()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var entries = HistoryStore.GetAll()
            .Where(h => query.Length == 0 ||
                        h.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        h.Url.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        HistoryList.Items.Clear();
        if (entries.Count == 0)
        {
            HistoryList.Items.Add(new TextBlock
            {
                Text = query.Length == 0 ? "Henüz gezinme geçmişi yok." : "Sonuç bulunamadı.",
                Margin = new Thickness(16, 12, 16, 12),
                Foreground = InternalUi.SecondaryText,
            });
            return;
        }

        foreach (var entry in entries)
        {
            HistoryList.Items.Add(Row(entry));
        }
    }

    private static Grid Row(HistoryEntry entry)
    {
        var row = new Grid { Padding = new Thickness(12, 8, 12, 8), ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new FontIcon
        {
            Glyph = "\uE81C",
            FontSize = 16,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitAccentBrush"],
            VerticalAlignment = VerticalAlignment.Center,
        };

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = entry.Title,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 520,
        });
        text.Children.Add(new TextBlock
        {
            Text = entry.Url,
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 520,
        });
        text.Children.Add(new TextBlock
        {
            Text = entry.VisitedUtc.ToLocalTime().ToString("dd.MM.yyyy HH:mm"),
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
        });

        var open = new Button
        {
            Content = new FontIcon { Glyph = "\uE8A7", FontSize = 12 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        open.Click += (s, e) => MainPage.Current?.NavigateTo(entry.Url);

        var delete = new Button
        {
            Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        delete.Click += (s, e) => HistoryStore.Remove(entry);

        Grid.SetColumn(open, 2);
        Grid.SetColumn(delete, 3);
        row.Children.Add(icon);
        row.Children.Add(text);
        row.Children.Add(open);
        row.Children.Add(delete);
        return row;
    }

    private async void ClearAll_Click(object sender, RoutedEventArgs e)
    {
        if (HistoryStore.GetAll().Count == 0)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Geçmişi temizle",
            Content = "Tüm gezinme geçmişi silinecek. Emin misiniz?",
            PrimaryButtonText = "Temizle",
            CloseButtonText = "Vazgeç",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            HistoryStore.Clear();
        }
    }
}
