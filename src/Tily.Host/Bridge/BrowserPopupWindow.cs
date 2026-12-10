using System.Runtime.InteropServices;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Tily.Core.Native;
using Windows.Foundation;
using Windows.Graphics;

namespace Tily.Host.Bridge;

internal sealed class BrowserPopupWindow : Window
{
    private const string FileResources = "file://*";
    private const int MinimumSize = 200;
    private const int DefaultWidth = 520;
    private const int DefaultHeight = 640;
    private const double StandardDpi = 96.0;

    private readonly WebView2 _view = new();

    private BrowserPopupWindow()
    {
        Content = _view;
        AppWindow.SetIcon(Path.Combine(AppContext.BaseDirectory, "Assets", "Tily.ico"));
        Closed += (_, _) => _view.Close();
    }

    public static async Task<BrowserPopupWindow?> OpenAsync(
        CoreWebView2Environment environment,
        CoreWebView2NewWindowRequestedEventArgs args,
        TypedEventHandler<CoreWebView2, CoreWebView2NewWindowRequestedEventArgs> newWindow,
        TypedEventHandler<CoreWebView2, CoreWebView2DownloadStartingEventArgs> download)
    {
        var deferral = args.GetDeferral();
        var popup = new BrowserPopupWindow();
        try
        {
            popup.Place(args.WindowFeatures);
            popup.Activate();
            var options = environment.CreateCoreWebView2ControllerOptions();
            options.ProfileName = BrowserView.ProfileName;
            await popup._view.EnsureCoreWebView2Async(environment, options);
            var core = popup._view.CoreWebView2;
            core.Settings.IsGeneralAutofillEnabled = true;
            core.Settings.IsPasswordAutosaveEnabled = true;
            core.NavigationStarting += BrowserView.CancelNetworkFile;
            core.FrameNavigationStarting += BrowserView.CancelNetworkFile;
            core.NewWindowRequested += newWindow;
            core.DownloadStarting += download;
            core.DocumentTitleChanged += (_, _) => popup.Title = core.DocumentTitle;
            core.WindowCloseRequested += (_, _) => popup.Close();
            args.NewWindow = core;
            args.Handled = true;
            core.AddWebResourceRequestedFilter(FileResources, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.Document);
            core.WebResourceRequested += (_, request) => BrowserView.BlockNetworkFile(environment, request);
            return popup;
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or ArgumentException)
        {
            args.Handled = true;
            popup.Close();
            return null;
        }
        finally
        {
            deferral.Complete();
        }
    }

    private void Place(CoreWebView2WindowFeatures features)
    {
        var scale = Math.Max(1u, WindowApi.GetDpiForWindow(WinRT.Interop.WindowNative.GetWindowHandle(this))) / StandardDpi;
        var requestedWidth = features.HasSize ? Math.Max(MinimumSize, (int)features.Width) : DefaultWidth;
        var requestedHeight = features.HasSize ? Math.Max(MinimumSize, (int)features.Height) : DefaultHeight;
        var position = features.HasPosition ? new PointInt32((int)(features.Left * scale), (int)(features.Top * scale)) : AppWindow.Position;
        var area = DisplayArea.GetFromPoint(position, DisplayAreaFallback.Nearest).WorkArea;
        var width = Math.Min((int)(requestedWidth * scale), area.Width);
        var height = Math.Min((int)(requestedHeight * scale), area.Height);
        var left = Math.Clamp(position.X, area.X, area.X + area.Width - width);
        var top = Math.Clamp(position.Y, area.Y, area.Y + area.Height - height);
        AppWindow.MoveAndResize(new RectInt32(left, top, width, height));
    }
}
