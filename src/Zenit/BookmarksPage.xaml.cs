using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using System;
using System.Linq;

namespace Zenit;

public sealed partial class BookmarksPage : Page
{
    public BookmarksPage()
    {
        InitializeComponent();
        Loaded += (s, e) =>
        {
            BookmarkStore.Changed += Refresh;
            Refresh();
        };
        Unloaded += (s, e) => BookmarkStore.Changed -= Refresh;
    }

    private void SearchBox_TextChanged(object sender, TextChangedEventArgs e) => Refresh();

    private void BookmarksList_ItemClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Grid row && row.Tag is Bookmark bookmark)
        {
            MainPage.Current?.NavigateTo(bookmark.Url);
        }
    }

    private void Refresh()
    {
        var query = SearchBox.Text?.Trim() ?? string.Empty;
        var items = BookmarkStore.GetAll()
            .Where(b => query.Length == 0 ||
                        b.Title.Contains(query, StringComparison.OrdinalIgnoreCase) ||
                        b.Url.Contains(query, StringComparison.OrdinalIgnoreCase))
            .ToList();

        BookmarksList.Items.Clear();
        if (items.Count == 0)
        {
            BookmarksList.Items.Add(new TextBlock
            {
                Text = query.Length == 0
                    ? "Henüz favori yok. Adres çubuğundaki yıldıza basarak ekleyin."
                    : "Sonuç bulunamadı.",
                Margin = new Thickness(16, 12, 16, 12),
                Foreground = InternalUi.SecondaryText,
            });
            return;
        }

        foreach (var bookmark in items)
        {
            BookmarksList.Items.Add(Row(bookmark));
        }
    }

    /// <summary>Sade satır: yıldız + başlık; tamamına tıklayınca açılır.</summary>
    private static Grid Row(Bookmark bookmark)
    {
        var row = new Grid { Padding = new Thickness(12, 6, 12, 6), ColumnSpacing = 12, Tag = bookmark };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new FontIcon
        {
            Glyph = "\uE734",
            FontSize = 15,
            Foreground = InternalUi.SecondaryText,
            VerticalAlignment = VerticalAlignment.Center,
        };

        var title = new TextBlock
        {
            Text = bookmark.Title,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(title, 1);

        var delete = new Button
        {
            Content = new FontIcon { Glyph = "\uE74D", FontSize = 11 },
            Padding = new Thickness(6),
            MinWidth = 0,
            Background = new Microsoft.UI.Xaml.Media.SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
        };
        delete.Click += (s, e) => BookmarkStore.Remove(bookmark.Url);
        Grid.SetColumn(delete, 2);

        row.Children.Add(icon);
        row.Children.Add(title);
        row.Children.Add(delete);
        return row;
    }

    private async void ClearAll_Click(object sender, RoutedEventArgs e)
    {
        if (BookmarkStore.GetAll().Count == 0)
        {
            return;
        }

        var dialog = new ContentDialog
        {
            Title = "Favorileri temizle",
            Content = "Tüm favoriler silinecek. Emin misiniz?",
            PrimaryButtonText = "Temizle",
            CloseButtonText = "Vazgeç",
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = XamlRoot,
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            BookmarkStore.Clear();
        }
    }
}
