using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;

namespace Zenit;

public sealed record StoreItem(
    string Id,
    string Name,
    string Description,
    string Author,
    string Version,
    string Script,
    string Category);

/// <summary>
/// Zenit Eklenti Mağazası: GitHub deposundaki store/catalog.json kataloğunu okur,
/// seçilen userscript'i %LOCALAPPDATA%\Zenit\Extensions altına kurar/kaldırır.
/// İnternet yoksa veya katalog bozuksa sessizce hata döndürür; uygulama çalışmaya devam eder.
/// </summary>
public static class ExtensionStoreService
{
    public const string CatalogUrl = "https://raw.githubusercontent.com/Lionapp1/Zenit/main/store/catalog.json";

    private static readonly HttpClient Http = CreateClient();
    private static List<StoreItem>? _cache;

    public static bool HasCache => _cache is not null;

    private static HttpClient CreateClient()
    {
        var client = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("ZenitBrowser/1.0");
        return client;
    }

    public static async Task<IReadOnlyList<StoreItem>> GetCatalogAsync(bool force = false)
    {
        if (!force && _cache is not null)
        {
            return _cache;
        }

        var json = await Http.GetStringAsync(CatalogUrl);
        using var doc = JsonDocument.Parse(json);
        var items = new List<StoreItem>();

        if (doc.RootElement.TryGetProperty("extensions", out var array) && array.ValueKind == JsonValueKind.Array)
        {
            foreach (var el in array.EnumerateArray())
            {
                var id = ReadString(el, "id");
                var name = ReadString(el, "name");
                var script = ReadString(el, "script");
                if (!IsValidId(id) || string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(script))
                {
                    continue;
                }

                items.Add(new StoreItem(
                    id,
                    name,
                    ReadString(el, "description"),
                    ReadString(el, "author", "Zenit"),
                    ReadString(el, "version", "1.0.0"),
                    script,
                    ReadString(el, "category", "Araç")));
            }
        }

        _cache = items;
        return items;
    }

    public static bool IsInstalled(string id)
        => IsValidId(id) && Directory.Exists(Path.Combine(ExtensionService.UserFolder, id));

    public static async Task InstallAsync(StoreItem item)
    {
        if (!IsValidId(item.Id))
        {
            throw new InvalidOperationException("Geçersiz eklenti kimliği.");
        }

        var scriptUri = Uri.TryCreate(item.Script, UriKind.Absolute, out var absolute)
            ? absolute
            : new Uri(new Uri(CatalogUrl), item.Script);

        var script = await Http.GetStringAsync(scriptUri);
        if (string.IsNullOrWhiteSpace(script))
        {
            throw new InvalidOperationException("Eklenti betiği boş.");
        }

        var dir = Path.Combine(ExtensionService.UserFolder, item.Id);
        Directory.CreateDirectory(dir);

        var manifest = JsonSerializer.Serialize(new Dictionary<string, string>
        {
            ["name"] = item.Name,
            ["description"] = item.Description,
            ["version"] = item.Version,
            ["author"] = item.Author,
            ["category"] = item.Category,
            ["script"] = "content.js",
            ["store"] = "true",
        });

        Storage.WriteAtomic(Path.Combine(dir, "manifest.json"), manifest);
        Storage.WriteAtomic(Path.Combine(dir, "content.js"), script);
    }

    public static bool Uninstall(string id) => ExtensionService.RemoveUser(id);

    private static string ReadString(JsonElement el, string name, string fallback = "")
        => el.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString() ?? fallback
            : fallback;

    private static bool IsValidId(string? id)
        => !string.IsNullOrWhiteSpace(id) && id.Length <= 48 && id.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_');
}
