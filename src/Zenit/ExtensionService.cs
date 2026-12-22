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
    /// <summary>
    /// Eklentiler için ortak çalışma zamanı yardımcısı: yükleme koruması,
    /// temizlik kaydı ve aç/kapat desteği. Her belgeye eklenti betiklerinden önce enjekte edilir.
    /// </summary>
    public const string RuntimeScript =
        "(function(){" +
        "var z=window.__zenit=window.__zenit||{};" +
        "z.loaded=z.loaded||{};" +
        "z.cleanups=z.cleanups||{};" +
        "z.onDisable=function(fn){var id=z.current;if(!id){return;}(z.cleanups[id]=z.cleanups[id]||[]).push(fn);};" +
        "z.disable=function(id){" +
        "(z.cleanups[id]||[]).forEach(function(fn){try{fn();}catch(e){}});" +
        "delete z.cleanups[id];delete z.loaded[id];};" +
        "})();";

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

    /// <summary>
    /// Eklenti betiğini kimlik + yükleme koruması ile sarar. Böylece eklenti
    /// çalışma zamanında açılıp kapatılabilir ve iki kez çalıştırılamaz.
    /// </summary>
    public static string Wrap(ExtensionInfo extension)
    {
        var script = File.ReadAllText(extension.ScriptPath);
        var id = JsonSerializer.Serialize(extension.Id);
        return "(function(){" +
               "if(window.top!==window){return;}" +
               "var z=window.__zenit;" +
               "if(!z||z.loaded[" + id + "]){return;}" +
               "z.loaded[" + id + "]=true;" +
               "z.current=" + id + ";" +
               script + "\n;" +
               "z.current=null;" +
               "})();";
    }

    /// <summary>Açık eklentilerin (sarılmış) betik içeriklerini döner.</summary>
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
                scripts.Add(Wrap(extension));
            }
            catch
            {
                // Betik okunamadı
            }
        }

        return scripts;
    }
}
