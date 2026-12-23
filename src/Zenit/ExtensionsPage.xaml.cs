using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Zenit;

public sealed partial class ExtensionsPage : Page
{
    private bool _suppressToggles;
    private bool _storeBusy;
    private IReadOnlyList<StoreItem> _storeItems = Array.Empty<StoreItem>();

    public ExtensionsPage()
    {
        InitializeComponent();
        // Sayfa onbellege alindigi icin her acilista guncel durumu yansit
        Loaded += async (s, e) => await ReloadAsync(forceStore: false);
    }

    private async Task ReloadAsync(bool forceStore)
    {
        LoadExtensions();
        await LoadChromeAsync();
        await LoadStoreAsync(forceStore);
    }

    // ----- Zenit (userscript) eklentileri -----

    private void LoadExtensions()
    {
        _suppressToggles = true;
        try
        {
            ExtensionsPanel.Children.Clear();
            var extensions = ExtensionService.Discover()
                .OrderByDescending(e => e.IsBuiltIn)
                .ThenBy(e => e.Name, StringComparer.CurrentCultureIgnoreCase)
                .ToList();

            BuiltInCountText.Text = extensions.Count == 0 ? "0 eklenti" : extensions.Count + " eklenti";

            if (extensions.Count == 0)
            {
                ExtensionsPanel.Children.Add(Message("Yüklü eklenti yok."));
                return;
            }

            for (var i = 0; i < extensions.Count; i++)
            {
                if (i > 0)
                {
                    ExtensionsPanel.Children.Add(InternalUi.Divider());
                }

                ExtensionsPanel.Children.Add(BuildExtensionRow(extensions[i]));
            }
        }
        finally
        {
            _suppressToggles = false;
        }
    }

    private Grid BuildExtensionRow(ExtensionInfo ext)
    {
        var row = new Grid
        {
            Padding = new Thickness(16, 10, 12, 10),
            ColumnSpacing = 12,
            MinHeight = 62,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (!ext.IsBuiltIn)
        {
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        }

        var content = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(new TextBlock
        {
            Text = ext.Name,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });

        if (!string.IsNullOrWhiteSpace(ext.Description))
        {
            content.Children.Add(new TextBlock
            {
                Text = ext.Description,
                FontSize = 12,
                Foreground = InternalUi.SecondaryText,
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }

        content.Children.Add(new TextBlock
        {
            Text = (ext.IsBuiltIn ? "Yerleşik" : "Kullanıcı") + " · v" + ext.Version,
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
        });
        Grid.SetColumn(content, 1);

        var toggle = new ToggleSwitch
        {
            IsOn = ExtensionService.IsEnabled(ext.Id),
            OnContent = "Açık",
            OffContent = "Kapalı",
            VerticalAlignment = VerticalAlignment.Center,
            Tag = ext.Id,
        };
        toggle.Toggled += ExtensionToggle_Toggled;
        Grid.SetColumn(toggle, 2);

        row.Children.Add(InternalUi.IconTile("\uEA86", 36, 16));
        row.Children.Add(content);
        row.Children.Add(toggle);

        if (!ext.IsBuiltIn)
        {
            var delete = InternalUi.GhostIconButton("\uE74D", 30, 12);
            AutomationProperties.SetName(delete, "Eklentiyi kaldır");
            delete.Click += async (s, e) => await RemoveExtensionAsync(ext);
            Grid.SetColumn(delete, 3);
            row.Children.Add(delete);
        }

        return row;
    }

    private void ExtensionToggle_Toggled(object sender, RoutedEventArgs e)
    {
        if (_suppressToggles || sender is not ToggleSwitch { Tag: string id } toggle)
        {
            return;
        }

        AppSettings.Current.Extensions[id] = toggle.IsOn;
        AppSettings.Save();
        MainPage.Current?.ApplyExtensionStates();

        var name = ExtensionService.Discover().FirstOrDefault(x => x.Id == id)?.Name ?? id;
        SavedText.Text = (toggle.IsOn ? "Açıldı: " : "Kapatıldı: ") + name;
    }

    private async Task RemoveExtensionAsync(ExtensionInfo ext)
    {
        if (MainPage.Current is not null)
        {
            await MainPage.Current.DisableExtensionAsync(ext.Id);
        }

        ExtensionService.RemoveUser(ext.Id);
        AppSettings.Current.Extensions.Remove(ext.Id);
        AppSettings.Save();

        SavedText.Text = "Kaldırıldı: " + ext.Name;
        LoadExtensions();
        RenderStore(_storeItems);
    }

    // ----- Eklenti Mağazası -----

    private async void StoreRefresh_Click(object sender, RoutedEventArgs e)
    {
        var ok = await LoadStoreAsync(forceStore: true);
        if (ok)
        {
            SavedText.Text = "Mağaza güncellendi.";
        }
    }

    private async Task<bool> LoadStoreAsync(bool forceStore)
    {
        if (_storeBusy)
        {
            return false;
        }

        _storeBusy = true;
        StoreRefreshButton.IsEnabled = false;
        try
        {
            if (!ExtensionStoreService.HasCache || forceStore)
            {
                StorePanel.Children.Clear();
                StorePanel.Children.Add(Message("Mağaza yükleniyor…"));
            }

            var items = await ExtensionStoreService.GetCatalogAsync(forceStore);
            _storeItems = items;
            RenderStore(items);
            return true;
        }
        catch
        {
            if (!ExtensionStoreService.HasCache)
            {
                StorePanel.Children.Clear();
                StorePanel.Children.Add(Message("Mağazaya ulaşılamadı. İnternet bağlantınızı kontrol edip \"Yenile\"ye basın."));
            }
            return false;
        }
        finally
        {
            _storeBusy = false;
            StoreRefreshButton.IsEnabled = true;
        }
    }

    private void RenderStore(IReadOnlyList<StoreItem> items)
    {
        StorePanel.Children.Clear();
        if (items.Count == 0)
        {
            StorePanel.Children.Add(Message("Mağazada henüz eklenti yok."));
            return;
        }

        for (var i = 0; i < items.Count; i++)
        {
            if (i > 0)
            {
                StorePanel.Children.Add(InternalUi.Divider());
            }

            StorePanel.Children.Add(BuildStoreRow(items[i]));
        }
    }

    private Grid BuildStoreRow(StoreItem item)
    {
        var row = new Grid
        {
            Padding = new Thickness(16, 10, 16, 10),
            ColumnSpacing = 12,
            MinHeight = 62,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var content = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(new TextBlock
        {
            Text = item.Name,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        content.Children.Add(new TextBlock
        {
            Text = item.Category + " · " + item.Author + " · v" + item.Version,
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (!string.IsNullOrWhiteSpace(item.Description))
        {
            content.Children.Add(new TextBlock
            {
                Text = item.Description,
                FontSize = 12,
                Foreground = InternalUi.SecondaryText,
                TextWrapping = TextWrapping.Wrap,
                MaxLines = 2,
                TextTrimming = TextTrimming.CharacterEllipsis,
            });
        }
        Grid.SetColumn(content, 1);

        var installed = ExtensionStoreService.IsInstalled(item.Id);
        var action = new Button
        {
            Content = installed ? "Kaldır" : "Yükle",
            VerticalAlignment = VerticalAlignment.Center,
            MinWidth = 88,
        };

        if (installed)
        {
            action.Click += async (s, e) =>
            {
                if (MainPage.Current is not null)
                {
                    await MainPage.Current.DisableExtensionAsync(item.Id);
                }

                ExtensionStoreService.Uninstall(item.Id);
                AppSettings.Current.Extensions.Remove(item.Id);
                AppSettings.Save();

                SavedText.Text = "Kaldırıldı: " + item.Name;
                LoadExtensions();
                RenderStore(_storeItems);
            };
        }
        else
        {
            action.Style = (Style)Application.Current.Resources["ZenitAccentButtonStyle"];
            action.Click += async (s, e) =>
            {
                action.IsEnabled = false;
                action.Content = "Yükleniyor…";
                try
                {
                    await ExtensionStoreService.InstallAsync(item);
                    AppSettings.Current.Extensions[item.Id] = true;
                    AppSettings.Save();
                    MainPage.Current?.ApplyExtensionStates();

                    SavedText.Text = "Yüklendi: " + item.Name;
                    LoadExtensions();
                    RenderStore(_storeItems);
                }
                catch
                {
                    action.IsEnabled = true;
                    action.Content = "Yükle";
                    SavedText.Text = "Yüklenemedi: " + item.Name;
                }
            };
        }
        Grid.SetColumn(action, 2);

        row.Children.Add(InternalUi.IconTile(StoreGlyph(item.Category), 36, 16));
        row.Children.Add(content);
        row.Children.Add(action);
        return row;
    }

    private static string StoreGlyph(string category) => category switch
    {
        "Görünüm" => "\uE790",
        "Medya" => "\uE714",
        "Okuma" => "\uE8A5",
        _ => "\uEA86",
    };

    // ----- Chrome (WebView2) eklentileri -----

    private async Task LoadChromeAsync()
    {
        ChromePanel.Children.Clear();
        var core = MainPage.Current?.ActiveCore;
        if (core is null)
        {
            ChromePanel.Children.Add(Message("Chrome eklentilerini yönetmek için açık bir sekme gerekli."));
            return;
        }

        try
        {
            var extensions = await core.Profile.GetBrowserExtensionsAsync();
            if (extensions.Count == 0)
            {
                ChromePanel.Children.Add(Message("Henüz Chrome eklentisi yüklenmedi. \"Klasörden yükle\" ile manifest.json içeren bir eklenti klasörü seçin."));
                return;
            }

            for (var i = 0; i < extensions.Count; i++)
            {
                if (i > 0)
                {
                    ChromePanel.Children.Add(InternalUi.Divider());
                }

                ChromePanel.Children.Add(BuildChromeRow(extensions[i]));
            }
        }
        catch (Exception ex)
        {
            ChromePanel.Children.Add(Message("Chrome eklentileri okunamadı: " + ex.Message));
        }
    }

    private Grid BuildChromeRow(CoreWebView2BrowserExtension extension)
    {
        var row = new Grid
        {
            Padding = new Thickness(16, 10, 12, 10),
            ColumnSpacing = 12,
            MinHeight = 56,
        };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

        var text = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        text.Children.Add(new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(extension.Name) ? "Chrome eklentisi" : extension.Name,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        text.Children.Add(new TextBlock
        {
            Text = extension.Id,
            FontSize = 11,
            Foreground = InternalUi.SecondaryText,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        Grid.SetColumn(text, 1);

        var toggle = new ToggleSwitch
        {
            IsOn = extension.IsEnabled,
            OnContent = "Açık",
            OffContent = "Kapalı",
            VerticalAlignment = VerticalAlignment.Center,
        };
        toggle.Toggled += async (s, e) =>
        {
            try
            {
                await extension.EnableAsync(toggle.IsOn);
                SavedText.Text = extension.Name + (toggle.IsOn ? " açıldı." : " kapatıldı.");
            }
            catch
            {
                SavedText.Text = "Chrome eklentisi güncellenemedi.";
            }
        };
        Grid.SetColumn(toggle, 2);

        var delete = InternalUi.GhostIconButton("\uE74D", 30, 12);
        AutomationProperties.SetName(delete, "Chrome eklentisini kaldır");
        delete.Click += async (s, e) =>
        {
            try
            {
                var name = extension.Name;
                await extension.RemoveAsync();
                SavedText.Text = "Kaldırıldı: " + name;
                await LoadChromeAsync();
            }
            catch
            {
                SavedText.Text = "Chrome eklentisi kaldırılamadı.";
            }
        };
        Grid.SetColumn(delete, 3);

        row.Children.Add(InternalUi.IconTile("\uEA86", 36, 16));
        row.Children.Add(text);
        row.Children.Add(toggle);
        row.Children.Add(delete);
        return row;
    }

    private async void LoadChrome_Click(object sender, RoutedEventArgs e)
    {
        var window = App.PrimaryWindow;
        var core = MainPage.Current?.ActiveCore;
        if (window is null || core is null)
        {
            SavedText.Text = "Chrome eklentisi yüklemek için açık bir sekme gerekli.";
            return;
        }

        try
        {
            var picker = new Windows.Storage.Pickers.FolderPicker
            {
                SuggestedStartLocation = Windows.Storage.Pickers.PickerLocationId.Downloads,
            };
            picker.FileTypeFilter.Add("*");
            WinRT.Interop.InitializeWithWindow.Initialize(picker, WinRT.Interop.WindowNative.GetWindowHandle(window));

            var folder = await picker.PickSingleFolderAsync();
            if (folder is null)
            {
                return;
            }

            if (!File.Exists(Path.Combine(folder.Path, "manifest.json")))
            {
                SavedText.Text = "Seçilen klasörde manifest.json bulunamadı.";
                return;
            }

            var added = await core.Profile.AddBrowserExtensionAsync(folder.Path);
            SavedText.Text = "Chrome eklentisi yüklendi: " + added.Name;
            await LoadChromeAsync();
        }
        catch (Exception ex)
        {
            SavedText.Text = "Chrome eklentisi yüklenemedi: " + ex.Message;
        }
    }

    private void OpenChromeStore_Click(object sender, RoutedEventArgs e)
    {
        MainPage.Current?.OpenInNewTab("https://chromewebstore.google.com/");
    }

    // ----- Ortak -----

    private static TextBlock Message(string text) => new()
    {
        Text = text,
        Margin = new Thickness(16, 14, 16, 14),
        Foreground = InternalUi.SecondaryText,
        FontSize = 12,
        TextWrapping = TextWrapping.Wrap,
    };

    private void OpenFolder_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Directory.CreateDirectory(ExtensionService.UserFolder);
            Process.Start(new ProcessStartInfo
            {
                FileName = "explorer.exe",
                Arguments = "\"" + ExtensionService.UserFolder + "\"",
                UseShellExecute = true,
            });
        }
        catch
        {
            // Klasör açılamadı
        }
    }
}
