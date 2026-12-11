using System.Runtime.InteropServices;
using System.Text.Json;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Web.WebView2.Core;
using Tily.Core.Browser;
using Tily.Core.Session;
using Tily.Core.Sync.Content;
using Windows.Foundation;

namespace Tily.Host.Bridge;

public sealed class BrowserFeed : IDisposable
{
    public const string Prefix = """{"type":"browser.""";
    private static readonly TimeSpan NavigationTimeout = TimeSpan.FromSeconds(30);

    private readonly Canvas _layer;
    private readonly Func<CoreWebView2Environment?> _environment;
    private readonly Action<object> _post;
    private readonly Action _focusInterface;
    private readonly Func<IReadOnlyList<string>> _shortcutChords;
    private readonly Func<string, string?> _pendingUrl;
    private readonly Func<string, string?> _acceptUrl;
    private readonly Action<string> _forgetUrl;
    private readonly Dictionary<string, BrowserView> _views = new();
    private readonly BrowserCallbacks _callbacks;
    private readonly BrowserDownloads _downloads;

    public BrowserFeed(Canvas layer, Func<CoreWebView2Environment?> environment, Action<object> post, Action focusInterface, Func<IReadOnlyList<string>> shortcutChords, Func<string, string?> pendingUrl, Func<string, string?> acceptUrl, Action<string> forgetUrl)
    {
        _shortcutChords = shortcutChords;
        _pendingUrl = pendingUrl;
        _acceptUrl = acceptUrl;
        _forgetUrl = forgetUrl;
        _layer = layer;
        _environment = environment;
        _post = post;
        _focusInterface = focusInterface;
        _downloads = new BrowserDownloads(layer.DispatcherQueue, post);
        _callbacks = new BrowserCallbacks(PostState, PostNewPane, PostKey, PostFocused, StartDownload);
    }

    public void Receive(string json)
    {
        BrowserCommandModel? command;
        try
        {
            command = JsonSerializer.Deserialize<BrowserCommandModel>(json, SessionRepository.JsonOptions);
        }
        catch (JsonException)
        {
            _post(new { type = "error", message = "Message du navigateur illisible." });
            return;
        }

        if (command is not null)
        {
            _ = HandleAsync(command);
        }
    }

    private async Task HandleAsync(BrowserCommandModel command)
    {
        try
        {
            var result = await DispatchAsync(command);
            if (command.Request > 0)
            {
                _post(new { type = "browser.reply", request = command.Request, result = result ?? new { } });
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException or ArgumentException or TimeoutException)
        {
            var message = exception is COMException ? $"Le navigateur a échoué : {exception.Message}" : exception.Message;
            _post(command.Request > 0 ? new { type = "browser.reply", request = command.Request, error = message } : new { type = "error", message });
        }
    }

    private async Task<object?> DispatchAsync(BrowserCommandModel command)
    {
        switch (command.Type)
        {
            case "browser.attach":
                await AttachAsync(command);
                return null;
            case "browser.bounds":
                Find(command)?.SetBounds(new Rect(command.X, command.Y, Math.Max(0, command.Width), Math.Max(0, command.Height)), command.Visible);
                return null;
            case "browser.snapshot":
                return new { image = await Require(command).SnapshotAsync() };
            case "browser.navigate":
                var url = BrowserAddress.Normalize(command.Url);
                return command.Request > 0 ? await Require(command).NavigateAsync(url, NavigationTimeout) : Navigate(Require(command), url);
            case "browser.back":
                Require(command).Back();
                return null;
            case "browser.reload":
                return command.Request > 0 ? await Require(command).ReloadAsync(NavigationTimeout) : Reload(Require(command));
            case "browser.viewport":
                var view = Require(command);
                await view.SetViewportAsync(BrowserViewports.Parse(command.Viewport));
                return view.State();
            case "browser.devtools":
                Require(command).OpenDevTools();
                return null;
            case "browser.focus":
                Find(command)?.Focus();
                return null;
            case "browser.close":
                Close(command.Pane);
                return null;
            case "browser.console":
                return Require(command).Log.Console(Level(command.Level), command.SinceLoad, Math.Max(1, command.Limit));
            case "browser.network":
                return Require(command).Log.Network(command.FailedOnly, command.SinceLoad, Math.Max(1, command.Limit));
            case "browser.screenshot":
                return await Require(command).CaptureAsync(BrowserViewports.Parse(command.Viewport), command.FullPage);
            case "browser.elements":
                return await BrowserDriver.SnapshotAsync(Require(command), command.Scope);
            case "browser.click":
                return await BrowserDriver.ClickAsync(Require(command), BrowserTargets.Required(command.Target), command.DoubleClick);
            case "browser.type":
                return await BrowserDriver.TypeAsync(Require(command), command.Target, command.Text ?? string.Empty, command.Clear, command.Submit);
            case "browser.press":
                return await BrowserDriver.PressAsync(Require(command), command.Target, command.Keys ?? string.Empty, command.Repeat);
            case "browser.scroll":
                return await BrowserDriver.ScrollAsync(Require(command), command.Target, BrowserScroll.Direction(command.Direction), command.Amount);
            case "browser.evaluate":
                return await BrowserDriver.EvaluateAsync(Require(command), command.Expression ?? string.Empty);
            case "browser.downloadAnswer":
                _downloads.Answer(command.Pane, command.Id, command.Confirmed);
                return null;
            case "browser.openPending":
                OpenPending(Require(command));
                return null;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private async Task AttachAsync(BrowserCommandModel command)
    {
        var paneId = command.Pane is null ? throw new InvalidOperationException("Identifiant de pane manquant.") : SessionIds.Require(command.Pane);
        if (_views.ContainsKey(paneId))
        {
            return;
        }

        var environment = _environment() ?? throw new InvalidOperationException("Tily démarre encore : réessayez dans un instant.");
        var view = new BrowserView(paneId, BrowserViewports.Parse(command.Viewport), _callbacks);
        _views[paneId] = view;
        _layer.Children.Add(view.Control);
        var pending = HasAddress(command.Url) ? null : _pendingUrl(paneId);
        try
        {
            await view.InitializeAsync(environment, pending is null && BrowserAddress.IsAllowed(command.Url) ? command.Url! : BrowserAddress.Blank, _shortcutChords());
            if (pending is not null)
            {
                _post(new { type = "browser.pending", pane = paneId, url = pending, host = SyncUrlPolicy.HostOf(pending) ?? pending });
            }
        }
        catch (Exception exception) when (exception is COMException or InvalidOperationException or ArgumentException)
        {
            Close(paneId);
            _post(new { type = "browser.failed", pane = paneId, message = $"Le navigateur n’a pas pu démarrer : {exception.Message}" });
        }
    }

    private void OpenPending(BrowserView view)
    {
        if (_acceptUrl(view.PaneId) is { } url && BrowserAddress.IsAllowed(url))
        {
            view.Navigate(url);
        }
    }

    private static object? Navigate(BrowserView view, string url)
    {
        view.Navigate(url);
        return null;
    }

    private static object? Reload(BrowserView view)
    {
        view.Reload();
        return null;
    }

    private static BrowserLogLevel Level(string? level) => level switch
    {
        null or "" or "log" => BrowserLogLevel.Log,
        "debug" => BrowserLogLevel.Debug,
        "warn" => BrowserLogLevel.Warn,
        "error" => BrowserLogLevel.Error,
        _ => throw new InvalidOperationException($"Niveau inconnu : « {level} ». Choisissez debug, log, warn ou error.")
    };

    public async void UpdateShortcuts()
    {
        var chords = _shortcutChords();
        foreach (var view in _views.Values.ToList())
        {
            try
            {
                await view.UpdateShortcutsAsync(chords);
            }
            catch (Exception exception) when (exception is COMException or InvalidOperationException)
            {
                _post(new { type = "error", message = $"Raccourcis non transmis au navigateur : {exception.Message}" });
            }
        }
    }

    private BrowserView? Find(BrowserCommandModel command) => command.Pane is { } paneId && _views.TryGetValue(paneId, out var view) ? view : null;

    private BrowserView Require(BrowserCommandModel command) =>
        Find(command) is { Ready: true } view ? view : throw new InvalidOperationException("Ce pane navigateur n’a pas encore démarré : affichez-le d’abord (tily_focus).");

    private void Close(string? paneId)
    {
        if (paneId is not null && _views.Remove(paneId, out var view))
        {
            _downloads.Forget(paneId);
            _layer.Children.Remove(view.Control);
            view.Dispose();
        }
    }

    private void PostState(BrowserView view)
    {
        var state = view.State();
        if (HasAddress(state.Url))
        {
            _forgetUrl(view.PaneId);
        }

        _post(new { type = "browser.state", state });
    }

    private static bool HasAddress(string? url) => BrowserAddress.IsAllowed(url) && !string.Equals(url, BrowserAddress.Blank, StringComparison.OrdinalIgnoreCase);

    private void PostNewPane(BrowserView view, string url) => _post(new { type = "browser.newPane", pane = view.PaneId, url });

    private void PostFocused(BrowserView view) => _post(new { type = "browser.focused", pane = view.PaneId });

    private void StartDownload(BrowserView view, CoreWebView2 source, CoreWebView2DownloadStartingEventArgs args) => _downloads.Start(view.PaneId, source, args);

    private void PostKey(BrowserView view, BrowserPageKeyModel key)
    {
        _focusInterface();
        _post(new { type = "browser.key", pane = view.PaneId, key });
    }

    public void Dispose()
    {
        _downloads.Dispose();
        foreach (var paneId in _views.Keys.ToList())
        {
            Close(paneId);
        }
    }
}

internal sealed class BrowserCommandModel
{
    public required string Type { get; init; }
    public string? Pane { get; init; }
    public string? Url { get; init; }
    public string? Viewport { get; init; }
    public string? Level { get; init; }
    public double X { get; init; }
    public double Y { get; init; }
    public double Width { get; init; }
    public double Height { get; init; }
    public bool Visible { get; init; }
    public bool SinceLoad { get; init; }
    public bool FailedOnly { get; init; }
    public bool FullPage { get; init; }
    public int Limit { get; init; }
    public int Request { get; init; }
    public BrowserTargetModel? Target { get; init; }
    public string? Scope { get; init; }
    public bool DoubleClick { get; init; }
    public string? Text { get; init; }
    public bool Clear { get; init; }
    public bool Submit { get; init; }
    public string? Keys { get; init; }
    public int Repeat { get; init; }
    public string? Direction { get; init; }
    public double? Amount { get; init; }
    public string? Expression { get; init; }
    public string? Id { get; init; }
    public bool Confirmed { get; init; }
}
