using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;

namespace Zenit;

internal sealed class TabEntry
{
    public WebView2 WebView { get; init; } = null!;
    public Frame NativeFrame { get; init; } = null!;
    public string? InternalUrl { get; set; }
    public bool IsInternal => !string.IsNullOrEmpty(InternalUrl);
}
