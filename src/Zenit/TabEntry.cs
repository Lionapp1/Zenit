using Microsoft.UI.Xaml.Controls;

namespace Zenit;

internal sealed class TabEntry
{
    public WebView2 WebView { get; init; } = null!;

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
}
