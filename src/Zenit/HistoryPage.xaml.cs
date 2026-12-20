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

    private void HistoryList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Grid row && row.Tag is HistoryEntry entry)
        {
            MainPage.Current?.NavigateTo(entry.Url);
        }
    }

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

    /// <summary>Sade satır: ikon + başlık + saat; tamamına tıklayınca açılır.</summary>
    private static Grid Row(HistoryEntry entry)
    {
        var row = new Grid { Padding = new Thickness(12, 6, 12, 6), ColumnSpacing = 12, Tag = entry };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new FontIcon
        {
            Glyph = "\uE81C",
            FontSize = 15,
            Foreground = InternalUi.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var title = new TextBlock
        {
            Text = entry.Title,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 1);

        var time = new TextBlock
        {
            Text = entry.VisitedUtc.ToLocalTime().ToString("dd.MM HH:mm"),
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(time, 2);

        var delete = new Button
        {
            Content = new FontIcon { Glyph = "\uE74D", FontSize = 11 },
            Padding = new Thickness(6),
            MinWidth = 0,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        delete.Click += (s, e) => HistoryStore.Remove(entry);
        Grid.SetColumn(delete, 3);

        row.Children.Add(icon);
        row.Children.Add(title);
        row.Children.Add(time);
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
