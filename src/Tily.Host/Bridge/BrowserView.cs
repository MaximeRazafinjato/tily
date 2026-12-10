using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text.Json;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Tily.Core.Browser;
using Windows.Foundation;

namespace Tily.Host.Bridge;

internal sealed class BrowserView : IDisposable
{
    public const string ProfileName = "browser";
    private const double OffscreenLeft = -20000;
    private const string FileResources = "file://*";
    private const int ForbiddenStatus = 403;
    private const string ForbiddenReason = "Forbidden";
    private static readonly TimeSpan ErrorsDelay = TimeSpan.FromMilliseconds(250);
    private static readonly TimeSpan SettleTimeout = TimeSpan.FromSeconds(2);
    private static readonly TimeSpan HiddenSuspendDelay = TimeSpan.FromSeconds(30);
    private static readonly BrowserViewportSizeModel DrivenSize = BrowserViewports.DesktopCapture;
    private static readonly string[] ConsoleEvents = [DevToolsConsole.ConsoleApiCalled, DevToolsConsole.ExceptionThrown, DevToolsConsole.EntryAdded];

    private readonly BrowserCallbacks _callbacks;
    private readonly DevToolsNetwork _network = new();
    private readonly BrowserNavigations _navigations;
    private readonly List<CoreWebView2DevToolsProtocolEventReceiver> _receivers = [];
    private readonly SemaphoreSlim _driving = new(1, 1);
    private readonly List<BrowserPopupWindow> _popups = [];
    private CoreWebView2? _core;
    private CoreWebView2Environment? _environment;
    private bool _disposed;
    private string? _keysScriptId;
    private readonly string _keysSecret = Convert.ToHexString(RandomNumberGenerator.GetBytes(32));
    private Rect _bounds;
    private bool _visible;
    private bool _capturing;
    private readonly DispatcherQueueTimer _errorsTimer;
    private readonly DispatcherQueueTimer _hiddenTimer;
    private bool _focusPending;
    private bool _errorsScheduled;
    private int _lastErrors;

    public BrowserView(string paneId, BrowserViewport viewport, BrowserCallbacks callbacks)
    {
        PaneId = paneId;
        Viewport = viewport;
        _callbacks = callbacks;
        _navigations = new BrowserNavigations(TimedOut);
        Control = new WebView2 { Visibility = Visibility.Collapsed, DefaultBackgroundColor = Microsoft.UI.Colors.White };
        Control.GotFocus += (_, _) => _callbacks.Focused(this);
        _errorsTimer = Control.DispatcherQueue.CreateTimer();
        _errorsTimer.Interval = ErrorsDelay;
        _errorsTimer.IsRepeating = false;
        _errorsTimer.Tick += (_, _) => PostErrorsNow();
        _hiddenTimer = Control.DispatcherQueue.CreateTimer();
        _hiddenTimer.Interval = HiddenSuspendDelay;
        _hiddenTimer.IsRepeating = false;
        _hiddenTimer.Tick += (_, _) => _ = SuspendHiddenAsync();
    }

    public string PaneId { get; }

    public WebView2 Control { get; }

    public BrowserLog Log { get; } = new();

    public BrowserViewport Viewport { get; private set; }

    public bool Ready => _core is not null;

    public bool Loading { get; private set; }

    public async Task InitializeAsync(CoreWebView2Environment environment, string url, IReadOnlyList<string> shortcutChords)
    {
        var options = environment.CreateCoreWebView2ControllerOptions();
        options.ProfileName = ProfileName;
        await Control.EnsureCoreWebView2Async(environment, options);
        _environment = environment;
        var core = Control.CoreWebView2;
        core.Settings.IsGeneralAutofillEnabled = true;
        core.Settings.IsPasswordAutosaveEnabled = true;
        core.NavigationStarting += HandleNavigationStarting;
        core.FrameNavigationStarting += CancelNetworkFile;
        core.NavigationCompleted += HandleNavigationCompleted;
        core.SourceChanged += (_, _) => PostState();
        core.DocumentTitleChanged += (_, _) => PostState();
        core.HistoryChanged += (_, _) => PostState();
        core.NewWindowRequested += HandleNewWindowRequested;
        core.DownloadStarting += HandleDownloadStarting;
        core.WebMessageReceived += HandleWebMessage;
        core.AddWebResourceRequestedFilter(FileResources, CoreWebView2WebResourceContext.All, CoreWebView2WebResourceRequestSourceKinds.Document);
        core.WebResourceRequested += (_, args) => BlockNetworkFile(environment, args);
        foreach (var name in ConsoleEvents)
        {
            var receiver = core.GetDevToolsProtocolEventReceiver(name);
            receiver.DevToolsProtocolEventReceived += (_, args) => ReceiveConsole(name, args.ParameterObjectAsJson);
            _receivers.Add(receiver);
        }

        foreach (var name in DevToolsNetwork.Events)
        {
            var receiver = core.GetDevToolsProtocolEventReceiver(name);
            receiver.DevToolsProtocolEventReceived += (_, args) => ReceiveNetwork(name, args.ParameterObjectAsJson);
            _receivers.Add(receiver);
        }

        _keysScriptId = await core.AddScriptToExecuteOnDocumentCreatedAsync(BrowserPageScript.Keys(shortcutChords, _keysSecret));
        await BrowserDevTools.EnableAsync(core);
        _core = core;
        await ApplyViewportAsync();
        core.Navigate(url);
    }

    public void SetBounds(Rect bounds, bool visible)
    {
        _bounds = bounds;
        _visible = visible;
        if (!_capturing)
        {
            Layout();
        }
    }

    public async Task SetViewportAsync(BrowserViewport viewport)
    {
        Viewport = viewport;
        Layout();
        await ApplyViewportAsync();
        PostState();
    }

    public void Navigate(string url) => _core?.Navigate(url);

    public async Task UpdateShortcutsAsync(IReadOnlyList<string> shortcutChords)
    {
        if (_core is not { } core)
        {
            return;
        }

        if (_keysScriptId is not null)
        {
            core.RemoveScriptToExecuteOnDocumentCreated(_keysScriptId);
        }

        _keysScriptId = await core.AddScriptToExecuteOnDocumentCreatedAsync(BrowserPageScript.Keys(shortcutChords, _keysSecret));
        await core.ExecuteScriptAsync(BrowserPageScript.Chords(shortcutChords));
    }

    public Task<BrowserNavigationModel> NavigateAsync(string url, TimeSpan timeout) => _navigations.WaitAsync(() => Require().Navigate(url), timeout);

    public Task<BrowserNavigationModel> ReloadAsync(TimeSpan timeout) => _navigations.WaitAsync(() => Require().Reload(), timeout);

    public void Back()
    {
        if (_core?.CanGoBack == true)
        {
            _core.GoBack();
        }
    }

    public void Reload() => _core?.Reload();

    public void OpenDevTools() => _core?.OpenDevToolsWindow();

    public void Focus()
    {
        _focusPending = Control.Visibility != Visibility.Visible;
        if (!_focusPending)
        {
            Control.Focus(FocusState.Programmatic);
        }
    }

    public BrowserStateModel State() => new(
        PaneId,
        _core?.Source ?? string.Empty,
        _core?.DocumentTitle ?? string.Empty,
        Loading,
        _core?.CanGoBack ?? false,
        _core?.CanGoForward ?? false,
        Log.ErrorCount(),
        BrowserViewports.Name(Viewport));

    public Task<BrowserCaptureModel> CaptureAsync(BrowserViewport viewport, bool fullPage)
    {
        var size = BrowserViewports.Capture(viewport);
        return DriveAsync(size, async core =>
        {
            var (width, height) = fullPage ? await BrowserDevTools.ContentSizeAsync(core) : (size.Width, size.Height);
            var data = await BrowserDevTools.ScreenshotAsync(core, width, height, fullPage);
            return new BrowserCaptureModel(data, width, height, size.Scale, BrowserViewports.Name(viewport), core.Source, core.DocumentTitle);
        });
    }

    public async Task<T> DriveAsync<T>(BrowserViewportSizeModel? emulated, Func<CoreWebView2, Task<T>> action)
    {
        var core = Require();
        await _driving.WaitAsync();
        _capturing = true;
        Wake();
        try
        {
            var offscreen = Control.Visibility != Visibility.Visible;
            if (offscreen)
            {
                Canvas.SetLeft(Control, OffscreenLeft);
                Control.Width = emulated?.Width ?? PaneWidth(DrivenSize.Width);
                Control.Height = emulated?.Height ?? DrivenSize.Height;
                Control.Visibility = Visibility.Visible;
            }

            if (emulated is not null)
            {
                await BrowserDevTools.EmulateAsync(core, emulated);
            }

            if (offscreen || emulated is not null)
            {
                await BrowserDevTools.SettleAsync(core);
            }

            return await action(core);
        }
        finally
        {
            _capturing = false;
            if (emulated is not null)
            {
                await ApplyViewportAsync();
            }

            Layout();
            _driving.Release();
        }
    }

    public Task<BrowserNavigationModel?> FollowAsync(Func<Task> action, TimeSpan timeout) => _navigations.FollowAsync(action, SettleQuietlyAsync, timeout);

    public async Task<string> SnapshotAsync() => Control.Visibility == Visibility.Visible ? await BrowserDevTools.PreviewAsync(Require()) : string.Empty;

    private async Task ApplyViewportAsync()
    {
        if (_core is not null)
        {
            await BrowserDevTools.ApplyPaneViewportAsync(_core, Viewport);
        }
    }

    private double PaneWidth(double available) => Viewport == BrowserViewport.Mobile ? Math.Min(BrowserViewports.MobilePaneWidth, available) : available;

    private async Task SettleQuietlyAsync()
    {
        if (_core is not { } core)
        {
            return;
        }

        try
        {
            await BrowserDevTools.SettleAsync(core).WaitAsync(SettleTimeout);
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or ArgumentException or TimeoutException)
        {
        }
    }

    private void Layout()
    {
        var width = PaneWidth(_bounds.Width);
        Canvas.SetLeft(Control, _bounds.X + (_bounds.Width - width) / 2);
        Canvas.SetTop(Control, _bounds.Y);
        Control.Width = Math.Max(0, width);
        Control.Height = Math.Max(0, _bounds.Height);
        Control.Visibility = _visible && _bounds.Width > 0 && _bounds.Height > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (Control.Visibility == Visibility.Visible)
        {
            Wake();
        }
        else if (!_hiddenTimer.IsRunning)
        {
            _hiddenTimer.Start();
        }

        if (_focusPending && Control.Visibility == Visibility.Visible)
        {
            _focusPending = false;
            Control.Focus(FocusState.Programmatic);
        }
    }

    private void HandleNavigationStarting(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args)
    {
        args.Cancel = BrowserAddress.IsNetworkFile(args.Uri);
        _navigations.Started(args.NavigationId);
        Loading = true;
        Log.StartLoad();
        _lastErrors = 0;
        PostState();
    }

    public static void BlockNetworkFile(CoreWebView2Environment environment, CoreWebView2WebResourceRequestedEventArgs args)
    {
        if (BrowserAddress.IsNetworkFile(args.Request.Uri))
        {
            args.Response = environment.CreateWebResourceResponse(null, ForbiddenStatus, ForbiddenReason, string.Empty);
        }
    }

    public static void CancelNetworkFile(CoreWebView2 sender, CoreWebView2NavigationStartingEventArgs args) =>
        args.Cancel = BrowserAddress.IsNetworkFile(args.Uri);

    private void HandleNavigationCompleted(CoreWebView2 sender, CoreWebView2NavigationCompletedEventArgs args)
    {
        Loading = false;
        var status = args.HttpStatusCode > 0 ? args.HttpStatusCode : (int?)null;
        var error = args.IsSuccess ? null : $"Chargement impossible : {args.WebErrorStatus}.";
        var result = new BrowserNavigationModel(sender.Source, sender.DocumentTitle, args.IsSuccess, status, error, Log.ErrorCount());
        _navigations.Completed(args.NavigationId, result);
        PostState();
    }

    private void HandleNewWindowRequested(CoreWebView2 sender, CoreWebView2NewWindowRequestedEventArgs args)
    {
        args.Handled = true;
        if (_disposed || !BrowserAddress.IsAllowed(args.Uri))
        {
            return;
        }

        if (args.WindowFeatures.HasSize || args.WindowFeatures.HasPosition)
        {
            _ = OpenPopupAsync(args);
            return;
        }

        _callbacks.NewPane(this, args.Uri);
    }

    private async Task OpenPopupAsync(CoreWebView2NewWindowRequestedEventArgs args)
    {
        if (_environment is null)
        {
            return;
        }

        if (await BrowserPopupWindow.OpenAsync(_environment, args, HandleNewWindowRequested, HandleDownloadStarting) is not { } popup)
        {
            return;
        }

        if (_disposed)
        {
            popup.Close();
            return;
        }

        _popups.Add(popup);
        popup.Closed += (_, _) => _popups.Remove(popup);
    }

    private void HandleDownloadStarting(CoreWebView2 sender, CoreWebView2DownloadStartingEventArgs args)
    {
        if (_disposed)
        {
            args.Cancel = true;
            return;
        }

        _callbacks.Download(this, sender, args);
    }

    private void HandleWebMessage(CoreWebView2 sender, CoreWebView2WebMessageReceivedEventArgs args)
    {
        string? message;
        try
        {
            message = args.TryGetWebMessageAsString();
        }
        catch (ArgumentException)
        {
            return;
        }

        if (BrowserPageScript.ReadKey(message, _keysSecret) is { } key)
        {
            _callbacks.Key(this, key);
        }
    }

    private void ReceiveConsole(string name, string json)
    {
        try
        {
            if (DevToolsConsole.Parse(name, json) is { } message)
            {
                Log.AddConsole(message);
                PostErrorsIfChanged();
            }
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
        }
    }

    private void ReceiveNetwork(string name, string json)
    {
        try
        {
            if (_network.Handle(name, json) is not { } finished)
            {
                return;
            }

            var entry = Log.AddNetwork(finished.Entry);
            PostErrorsIfChanged();
            if (finished.NeedsBody)
            {
                _ = AttachBodyAsync(entry.Sequence, finished.RequestId);
            }
        }
        catch (Exception exception) when (exception is JsonException or KeyNotFoundException or InvalidOperationException)
        {
        }
    }

    private async Task AttachBodyAsync(long sequence, string requestId)
    {
        try
        {
            if (await BrowserDevTools.ResponseBodyAsync(Require(), requestId) is { } body)
            {
                Log.AttachBody(sequence, body);
            }
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or System.Runtime.InteropServices.COMException or ArgumentException)
        {
        }
    }

    private void PostErrorsIfChanged()
    {
        if (!_errorsScheduled)
        {
            _errorsScheduled = true;
            _errorsTimer.Start();
        }
    }

    private void PostErrorsNow()
    {
        _errorsScheduled = false;
        var errors = Log.ErrorCount();
        if (errors != _lastErrors)
        {
            _lastErrors = errors;
            PostState();
        }
    }

    private void Wake()
    {
        if (_core is not { } core)
        {
            return;
        }

        _hiddenTimer.Stop();
        if (core.IsSuspended)
        {
            core.Resume();
        }

        if (core.MemoryUsageTargetLevel != CoreWebView2MemoryUsageTargetLevel.Normal)
        {
            core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Normal;
        }

        if (Control.Visibility != Visibility.Visible)
        {
            _hiddenTimer.Start();
        }
    }

    private async Task SuspendHiddenAsync()
    {
        if (_core is not { } core || _capturing || Control.Visibility == Visibility.Visible)
        {
            return;
        }

        core.MemoryUsageTargetLevel = CoreWebView2MemoryUsageTargetLevel.Low;
        try
        {
            await core.TrySuspendAsync();
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException)
        {
        }
    }

    private BrowserNavigationModel TimedOut(string error) => new(_core?.Source ?? string.Empty, _core?.DocumentTitle ?? string.Empty, false, null, error, Log.ErrorCount());

    private void PostState() => _callbacks.StateChanged(this);

    private CoreWebView2 Require()
    {
        var core = _core ?? throw new InvalidOperationException("Le navigateur de ce pane démarre encore : réessayez dans un instant.");
        Wake();
        return core;
    }

    public void Dispose()
    {
        _disposed = true;
        foreach (var popup in _popups.ToList())
        {
            popup.Close();
        }

        _navigations.Close();
        _errorsTimer.Stop();
        _hiddenTimer.Stop();
        Control.Close();
    }
}
