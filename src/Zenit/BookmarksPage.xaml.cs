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

    private static Grid Row(Bookmark bookmark)
    {
        var row = new Grid { Padding = new Thickness(12, 8, 12, 8), ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var icon = new FontIcon
        {
            Glyph = "\uE735",
            FontSize = 16,
            Foreground = (Microsoft.UI.Xaml.Media.Brush)Application.Current.Resources["ZenitAccentBrush"],
            VerticalAlignment = VerticalAlignment.Center,
        };

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = bookmark.Title,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 520,
        });
        text.Children.Add(new TextBlock
        {
            Text = bookmark.Url,
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxWidth = 520,
        });

        var open = new Button
        {
            Content = new FontIcon { Glyph = "\uE8A7", FontSize = 12 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        open.Click += (s, e) => MainPage.Current?.NavigateTo(bookmark.Url);

        var delete = new Button
        {
            Content = new FontIcon { Glyph = "\uE74D", FontSize = 12 },
            VerticalAlignment = VerticalAlignment.Center,
        };
        delete.Click += (s, e) => BookmarkStore.Remove(bookmark.Url);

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
