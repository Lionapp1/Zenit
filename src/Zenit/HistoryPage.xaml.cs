using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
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
        var empty = entries.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        HistoryList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

        if (empty)
        {
            EmptyTitle.Text = query.Length == 0 ? "Henüz gezinme geçmişi yok" : "Sonuç bulunamadı";
            EmptySubtitle.Text = query.Length == 0
                ? "Ziyaret ettiğiniz sayfalar burada listelenir."
                : "Farklı bir kelimeyle aramayı deneyin.";
            return;
        }

        foreach (var entry in entries)
        {
            HistoryList.Items.Add(Row(entry));
        }
    }

    /// <summary>Sade satır: ikon + başlık/adres + saat + kaldır; tamamına tıklayınca açılır.</summary>
    private static Grid Row(HistoryEntry entry)
    {
        var row = new Grid
        {
            Padding = new Thickness(10, 4, 8, 4),
            ColumnSpacing = 12,
            MinHeight = 48,
            Tag = entry,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var host = Uri.TryCreate(entry.Url, UriKind.Absolute, out var uri) ? uri.Host : entry.Url;
        var text = InternalUi.TextBlockStack(entry.Title, host);
        Grid.SetColumn(text, 1);

        var time = new TextBlock
        {
            Text = entry.VisitedUtc.ToLocalTime().ToString("dd.MM HH:mm"),
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(time, 2);

        var delete = InternalUi.GhostIconButton("\uE74D", 30, 12);
        AutomationProperties.SetName(delete, "Geçmiş kaydını sil");
        delete.Click += (s, e) => HistoryStore.Remove(entry);
        Grid.SetColumn(delete, 3);

        row.Children.Add(InternalUi.IconTile("\uE81C", 34, 15));
        row.Children.Add(text);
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
