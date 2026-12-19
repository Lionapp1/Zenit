using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Zenit;

public sealed record ExtensionInfo(string Id, string Name, string ScriptPath);

/// <summary>
/// Basit kullanıcı betiği (userscript) tabanlı eklenti sistemi.
/// Eklentiler iki klasörden yüklenir: uygulama klasöründeki "Extensions"
/// (kurulu gelenler) ve %LOCALAPPDATA%\Zenit\Extensions (kullanıcı eklentileri).
/// Her eklenti bir klasördür: manifest.json + betik dosyası.
/// </summary>
public static class ExtensionService
{
    private static string BuiltInFolder => Path.Combine(AppContext.BaseDirectory, "Extensions");

    private static string UserFolder => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "Zenit",
        "Extensions");

    /// <summary>Kurulu tüm eklentileri bulur.</summary>
    public static List<ExtensionInfo> Discover()
    {
        var extensions = new List<ExtensionInfo>();

        foreach (var folder in new[] { BuiltInFolder, UserFolder })
        {
            try
            {
                if (!Directory.Exists(folder))
                {
                    continue;
                }

                foreach (var dir in Directory.GetDirectories(folder))
                {
                    var manifestPath = Path.Combine(dir, "manifest.json");
                    if (!File.Exists(manifestPath))
                    {
                        continue;
                    }

                    using var doc = JsonDocument.Parse(File.ReadAllText(manifestPath));
                    var root = doc.RootElement;

                    var id = Path.GetFileName(dir);
                    var name = root.TryGetProperty("name", out var n) ? n.GetString() ?? id : id;
                    var scriptFile = root.TryGetProperty("script", out var sf) ? sf.GetString() ?? "content.js" : "content.js";
                    var scriptPath = Path.Combine(dir, scriptFile);

                    if (File.Exists(scriptPath))
                    {
                        extensions.Add(new ExtensionInfo(id, name, scriptPath));
                    }
                }
            }
            catch
            {
                // Klasör okunamadı
            }
        }

        return extensions;
    }

    public static bool IsEnabled(string id)
    {
        return !AppSettings.Current.Extensions.TryGetValue(id, out var enabled) || enabled;
    }

    /// <summary>Açık eklentilerin betik içeriklerini döner.</summary>
    public static List<string> GetEnabledScripts()
    {
        var scripts = new List<string>();

        foreach (var extension in Discover())
        {
            if (!IsEnabled(extension.Id))
            {
                continue;
            }

            try
            {
                scripts.Add(File.ReadAllText(extension.ScriptPath));
            }
            catch
            {
                // Betik okunamadı
            }
        }

        return scripts;
    }
}
