using Microsoft.Web.WebView2.Core;
using Tily.Core.Browser;

namespace Tily.Host.Bridge;

internal sealed record BrowserNavigationModel(string Url, string Title, bool Success, int? Status, string? Error, int Errors);

internal sealed record BrowserStateModel(string Pane, string Url, string Title, bool Loading, bool CanGoBack, bool CanGoForward, int Errors, string Viewport);

internal sealed record BrowserCaptureModel(string Png, int Width, int Height, double Scale, string Viewport, string Url, string Title)
{
    public const double MaxFullPageHeight = 16000;
}

internal sealed record BrowserActionModel(string Target, int? Matches, string Url, string Title, int Errors, BrowserNavigationModel? Navigation, string? Value, string? Focused);

internal sealed record BrowserCallbacks(
    Action<BrowserView> StateChanged,
    Action<BrowserView, string> NewPane,
    Action<BrowserView, BrowserPageKeyModel> Key,
    Action<BrowserView> Focused,
    Action<BrowserView, CoreWebView2, CoreWebView2DownloadStartingEventArgs> Download);
