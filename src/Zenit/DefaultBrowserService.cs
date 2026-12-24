using System;
using System.Diagnostics;
using System.IO;
using Microsoft.Win32;

namespace Zenit;

/// <summary>
/// Zenit'i Windows'ta varsayılan tarayıcı adayı olarak kaydeder ve
/// Windows varsayılan uygulamalar ayarlarını açar.
/// Not: Windows 10/11'de son kararı kullanıcı Ayarlar'dan verir; uygulama
/// varsayılanı sessizce zorlayamaz.
/// </summary>
public static class DefaultBrowserService
{
    private const string AppName = "Zenit";
    private const string ProgId = "ZenitHTML";
    private const string AppRegPath = @"Software\Clients\StartMenuInternet\Zenit";

    public static string? GetExePath()
    {
        try
        {
            return Environment.ProcessPath;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>Tarayıcı aday kaydını (HKCU) yazar; Windows Ayarlar'da görünmesini sağlar.</summary>
    public static bool RegisterAsBrowserCandidate()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        var exe = GetExePath();
        if (string.IsNullOrWhiteSpace(exe) || !File.Exists(exe))
        {
            return false;
        }

        try
        {
            var exeQuoted = "\"" + exe + "\"";
            var command = exeQuoted + " \"%1\"";
            var icon = exeQuoted + ",0";

            using (var app = Registry.CurrentUser.CreateSubKey(AppRegPath))
            {
                app.SetValue("", AppName);
                using (var cap = app.CreateSubKey("Capabilities"))
                {
                    cap.SetValue("ApplicationName", "Zenit");
                    cap.SetValue("ApplicationDescription", "Zenit Web Tarayıcısı");
                    cap.SetValue("ApplicationIcon", icon);
                    using (var urlAssoc = cap.CreateSubKey("URLAssociations"))
                    {
                        urlAssoc.SetValue("http", ProgId);
                        urlAssoc.SetValue("https", ProgId);
                    }
                    using (var fileAssoc = cap.CreateSubKey("FileAssociations"))
                    {
                        fileAssoc.SetValue(".htm", ProgId);
                        fileAssoc.SetValue(".html", ProgId);
                    }
                }
                using (var defaultIcon = app.CreateSubKey("DefaultIcon"))
                {
                    defaultIcon.SetValue("", icon);
                }
                using (var shellCmd = app.CreateSubKey(@"shell\open\command"))
                {
                    shellCmd.SetValue("", command);
                }
            }

            using (var classes = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId))
            {
                classes.SetValue("", "Zenit HTML Belgesi");
                classes.SetValue("AppUserModelId", "Zenit.Browser");
                using (var iconKey = classes.CreateSubKey("DefaultIcon"))
                {
                    iconKey.SetValue("", icon);
                }
                using (var cmd = classes.CreateSubKey(@"shell\open\command"))
                {
                    cmd.SetValue("", command);
                }
            }

            // https/http için uygulama sınıfı kaydı
            using (var apps = Registry.CurrentUser.CreateSubKey(@"Software\Classes\" + ProgId + @"\Application"))
            {
                apps.SetValue("ApplicationName", "Zenit");
                apps.SetValue("ApplicationDescription", "Zenit Web Tarayıcısı");
                apps.SetValue("ApplicationIcon", icon);
            }

            using (var registered = Registry.CurrentUser.CreateSubKey(@"Software\RegisteredApplications"))
            {
                registered.SetValue("Zenit", AppRegPath + @"\Capabilities");
            }

            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Windows Varsayılan Uygulamalar ayarlarını açar.</summary>
    public static void OpenDefaultAppsSettings()
    {
        try
        {
            // Kullanıcıyı doğrudan varsayılan uygulamalar sayfasına götür
            Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:defaultapps",
                UseShellExecute = true,
            });
        }
        catch
        {
            try
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = "ms-settings:defaults",
                    UseShellExecute = true,
                });
            }
            catch { }
        }
    }

    /// <summary>HTTP protokolü için varsayılan uygulama seçicisini açmaya çalışır (Windows).</summary>
    public static void OpenDefaultBrowserPicker()
    {
        try
        {
            // Windows 11 "varsayılanlar" sayfası: arama ile Zenit'i göstermek kullanıcıyı yönlendirir
            Process.Start(new ProcessStartInfo
            {
                FileName = "ms-settings:defaultapps?registeredAppUserId=Zenit",
                UseShellExecute = true,
            });
        }
        catch
        {
            OpenDefaultAppsSettings();
        }
    }

    /// <summary>Zenit şu an varsayılan tarayıcı mı? (HTTP için kaba kontrol)</summary>
    public static bool IsDefaultBrowser()
    {
        if (!OperatingSystem.IsWindows())
        {
            return false;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\Shell\Associations\UrlAssociations\http\UserChoice");
            var progId = key?.GetValue("ProgId") as string;
            if (string.IsNullOrWhiteSpace(progId))
            {
                // HKCU yoksa HKLM/varsayılanı deneyemeyiz; bilinmiyor
                return false;
            }

            return progId.Contains("Zenit", StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }
}
