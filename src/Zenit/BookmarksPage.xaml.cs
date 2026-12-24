using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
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
        var empty = items.Count == 0;
        EmptyState.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
        BookmarksList.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;

        if (empty)
        {
            EmptyTitle.Text = query.Length == 0 ? "Henüz favori yok" : "Sonuç bulunamadı";
            EmptySubtitle.Text = query.Length == 0
                ? "Adres çubuğundaki yıldıza basarak sayfa ekleyin."
                : "Farklı bir kelimeyle aramayı deneyin.";
            return;
        }

        foreach (var bookmark in items)
        {
            BookmarksList.Items.Add(Row(bookmark));
        }
    }

    /// <summary>Sade satır: yıldız + başlık/adres + yeni sekmede aç + kaldır; tamamına tıklayınca açılır.</summary>
    private static Grid Row(Bookmark bookmark)
    {
        var row = new Grid
        {
            Padding = new Thickness(10, 4, 8, 4),
            ColumnSpacing = 8,
            MinHeight = 48,
            Tag = bookmark,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var host = Uri.TryCreate(bookmark.Url, UriKind.Absolute, out var uri) ? uri.Host : bookmark.Url;
        var text = InternalUi.TextBlockStack(bookmark.Title, host);
        Grid.SetColumn(text, 1);

        var openNew = InternalUi.GhostIconButton("\uE8A7", 30, 12);
        AutomationProperties.SetName(openNew, "Yeni sekmede aç");
        openNew.Click += (s, e) => MainPage.Current?.OpenInNewTab(bookmark.Url);
        Grid.SetColumn(openNew, 2);

        var delete = InternalUi.GhostIconButton("\uE74D", 30, 12);
        AutomationProperties.SetName(delete, "Favoriyi kaldır");
        delete.Click += (s, e) => BookmarkStore.Remove(bookmark.Url);
        Grid.SetColumn(delete, 3);

        row.Children.Add(InternalUi.IconTile("\uE734", 34, 15));
        row.Children.Add(text);
        row.Children.Add(openNew);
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
