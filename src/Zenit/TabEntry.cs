using System;
using System.Threading.Tasks;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Zenit;

internal sealed class TabEntry
{
    public WebView2 WebView { get; init; } = null!;

    /// <summary>Sekmenin WebView2'sini barındıran katman (görünürlük için).</summary>
    public Grid HostGrid { get; init; } = null!;

    /// <summary>Sekmenin ait olduğu TabViewItem.</summary>
    public TabViewItem Tab { get; set; } = null!;

    /// <summary>WebView2 henüz başlatılmadıysa açılacak adres.</summary>
    public string? PendingUrl { get; set; }

    /// <summary>WebView2 (CoreWebView2) bir kez başlatıldı mı.</summary>
    public bool Initialized { get; set; }

    /// <summary>Arka planda askıya alındı mı.</summary>
    public bool Suspended { get; set; }

    /// <summary>CoreWebView2 olayları bir kez bağlandı mı.</summary>
    public bool EventsAttached { get; set; }

    /// <summary>Belge betiklerinin kaydı; ilk gezinmeden önce tamamlanması beklenir.</summary>
    public Task? ScriptsReady { get; set; }

    /// <summary>Bu sekmede bir sayfa yükleniyor mu (ilerleme çizgisi için).</summary>
    public bool IsLoading { get; set; }

    /// <summary>Şu an yüklenen (veya son denenen) ana çerçeve adresi.</summary>
    public string? NavigatingUrl { get; set; }

    /// <summary>Son gezinme başarısız olduysa açılamayan adres; başarıda/null olur.</summary>
    public string? FailedUrl { get; set; }

    /// <summary>Son gezinme hatasının WebView2 nedeni.</summary>
    public CoreWebView2WebErrorStatus FailureStatus { get; set; }

    /// <summary>Son başlatılan indirmenin adresi (indirme kaynaklı gezinme iptalini hata saymamak için).</summary>
    public string? LastDownloadUrl { get; set; }

    /// <summary>Son indirme başlangıç zamanı (UTC).</summary>
    public DateTime LastDownloadAtUtc { get; set; }

    /// <summary>Sekme sabitlendi mi (pin): kapatılamaz, en solda kalır, oturumda pinli geri gelir.</summary>
    public bool IsPinned { get; set; }

    /// <summary>Bu sekmede ses çalıyor mu (arka plana alınsa bile askıya alınmaz).</summary>
    public bool IsPlayingAudio { get; set; }
}
