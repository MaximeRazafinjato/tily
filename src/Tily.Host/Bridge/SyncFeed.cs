using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Google;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;

namespace Tily.Host.Bridge;

public sealed partial class SyncFeed : IDisposable
{
    public const string Prefix = "sync.";
    public const string ReleaseCommand = "sync.release";
    public const string InheritCommand = "sync.inherit";
    public static readonly IReadOnlySet<string> DetachedCommands = new HashSet<string>(StringComparer.Ordinal) { ReleaseCommand, InheritCommand };
    private static readonly TimeSpan RegistryCheckPeriod = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan AutomaticSendDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan StableStartupDelay = TimeSpan.FromSeconds(30);
    private static readonly TimeSpan PreviewLifetime = TimeSpan.FromMinutes(30);
    private static readonly TimeSpan StartupWait = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(5);

    private readonly SyncHostOptionsModel _options;
    private readonly Lock _lock = new();
    private readonly BackgroundQueue _queue;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly ManualResetEventSlim _started = new(false);
    private readonly SyncStoreSlot _store = new();
    private readonly SyncKeyStore _keys;
    private readonly SyncTokenStore _tokens;
    private readonly SyncBackupStore _backups;
    private readonly SyncRescueMarker _marker;
    private readonly SyncEngine _engine;
    private readonly SyncCoordinator _coordinator;
    private readonly HttpClient _http;
    private readonly GoogleOAuthClient _oauth;
    private readonly Timer _registryTimer;
    private readonly Timer _sendTimer;
    private readonly Timer _markerTimer;
    private readonly Timer _previewTimer;
    private SyncQuarantineModel _quarantine = SyncQuarantineModel.Empty;
    private IReadOnlyDictionary<string, string> _pendingUrls = new Dictionary<string, string>();
    private SyncRescueModel? _rescue;
    private string? _lastAutomatic;
    private bool _disposed;

    public SyncFeed(SyncHostOptionsModel options)
    {
        _options = options;
        var dataDirectory = options.DataDirectory;
        _queue = new BackgroundQueue(Fail);
        _keys = new SyncKeyStore(dataDirectory);
        _tokens = new SyncTokenStore(dataDirectory);
        _backups = new SyncBackupStore(dataDirectory);
        _marker = new SyncRescueMarker(dataDirectory);
        _engine = new SyncEngine(_store, _keys, new SyncLocalRegistryStore(dataDirectory), TimeProvider.System);
        _coordinator = new SyncCoordinator(dataDirectory, _engine, new SyncSettingsRepository(dataDirectory), _backups, TimeProvider.System);
        _http = GoogleHttp.Create(options.Version);
        _oauth = new GoogleOAuthClient(_http, options.Client);
        _registryTimer = new Timer(_ => CheckInBackground(false));
        _sendTimer = new Timer(_ => SendAutomatically());
        _markerTimer = new Timer(_ => _queue.Enqueue(ForgetStableMarker));
        _previewTimer = new Timer(_ => ExpirePreview());
    }

    public SyncQuarantineModel Quarantine
    {
        get
        {
            _started.Wait(StartupWait);
            lock (_lock)
            {
                return _quarantine;
            }
        }
    }

    public SyncRescueModel? Rescue
    {
        get
        {
            _started.Wait(StartupWait);
            lock (_lock)
            {
                return _rescue;
            }
        }
    }

    public void Start() => _queue.Enqueue(() =>
    {
        try
        {
            var rescue = _marker.CountStartup();
            var session = ReadSession();
            var quarantine = session is null ? _coordinator.Settings().Quarantine : _coordinator.Prune(session);
            lock (_lock)
            {
                _rescue = rescue is { NeedsRescue: true } ? rescue : null;
                _lastAutomatic = session is null ? null : _coordinator.AutomaticFingerprint(session);
            }

            SetQuarantine(quarantine, false);
            OpenStoredConnection();
            SetPhase(InitialPhase());
        }
        finally
        {
            _started.Set();
        }
    });

    public void InterfaceReady()
    {
        _queue.Enqueue(() =>
        {
            if (Rescue is null && _marker.Read() is { IsStable: true })
            {
                _markerTimer.Change(StableStartupDelay, Timeout.InfiniteTimeSpan);
            }

            var sync = _coordinator.Settings();
            PostStateNow();
            if (!sync.Enabled || !IsConnected)
            {
                return;
            }

            CheckInBackground(sync.Mode == SyncMode.Automatic && Rescue is null);
        });
    }

    public void LocalChanged() => _queue.Enqueue(() =>
    {
        var sync = _coordinator.Settings();
        if (sync.Enabled && sync.Mode == SyncMode.Automatic && Rescue is null && PhaseIs(SyncFeedPhase.Ready))
        {
            _sendTimer.Change(AutomaticSendDelay, Timeout.InfiniteTimeSpan);
        }
    });

    public void SessionSaved(SessionModel session) => _queue.Enqueue(() =>
    {
        if (TakeAppliedSave(session))
        {
            _coordinator.SessionApplied(session, _options.Settings());
            _marker.Advance(SyncRescuePhase.Saved);
            lock (_lock)
            {
                _lastAutomatic = _coordinator.AutomaticFingerprint(session);
            }

            return;
        }

        var sync = _coordinator.Settings();
        if (!sync.Enabled || sync.Mode != SyncMode.Automatic)
        {
            return;
        }

        var fingerprint = _coordinator.AutomaticFingerprint(session);
        string? previous;
        lock (_lock)
        {
            previous = _lastAutomatic;
            _lastAutomatic = fingerprint;
        }

        if (previous is not null && fingerprint is not null && !string.Equals(previous, fingerprint, StringComparison.Ordinal))
        {
            LocalChanged();
        }
    });

    public string? PendingUrl(string paneId)
    {
        _started.Wait(StartupWait);
        lock (_lock)
        {
            return _pendingUrls.GetValueOrDefault(paneId);
        }
    }

    public string? AcceptUrl(string paneId)
    {
        string? url;
        lock (_lock)
        {
            if (!_pendingUrls.TryGetValue(paneId, out url))
            {
                return null;
            }

            _pendingUrls = _pendingUrls.Where(pair => !string.Equals(pair.Key, paneId, StringComparison.OrdinalIgnoreCase)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        }

        _queue.Enqueue(() =>
        {
            _coordinator.AcceptUrl(paneId);
            SetQuarantine(_coordinator.Settings().Quarantine, true);
        });
        return url;
    }

    public void ForgetUrl(string paneId)
    {
        lock (_lock)
        {
            if (!_pendingUrls.ContainsKey(paneId))
            {
                return;
            }

            _pendingUrls = _pendingUrls.Where(pair => !string.Equals(pair.Key, paneId, StringComparison.OrdinalIgnoreCase)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);
        }

        _queue.Enqueue(() => _coordinator.ForgetUrl(paneId));
    }

    private void RunInBackground(SyncFeedOperation? busy, bool quiet, Func<CancellationToken, Task> work) => _ = Task.Run(() => RunAsync(busy, quiet, work));

    private async Task RunAsync(SyncFeedOperation? busy, bool quiet, Func<CancellationToken, Task> work, bool announce = true)
    {
        var failed = false;
        var token = ConnectionToken();
        try
        {
            await _gate.WaitAsync(token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            if (announce && !quiet)
            {
                SetBusy(busy, true);
            }

            await work(token);
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
        }
        catch (SyncAccessRevokedException)
        {
            Revoked();
            failed = true;
        }
        catch (SyncRemoteStateException exception)
        {
            ApplyStatus(exception.Status);
            failed = true;
        }
        catch (Exception exception) when (quiet && IsTransient(exception))
        {
        }
        catch (Exception exception)
        {
            SetError(MessageOf(exception));
            if (quiet)
            {
                _options.PostMain(new { type = "sync.warning", message = MessageOf(exception) });
            }

            failed = true;
        }
        finally
        {
            SetBusy(null, false);
            _gate.Release();
            if (announce || failed)
            {
                PostState();
            }
        }
    }

    private void Fail(Exception exception)
    {
        SetError(MessageOf(exception));
        PostState();
    }

    private static string MessageOf(Exception exception) => exception switch
    {
        SyncException => exception.Message,
        HttpRequestException => GoogleMessages.Unreachable,
        IOException or UnauthorizedAccessException => SyncFeedMessages.LocalFiles,
        _ => SyncFeedMessages.Unexpected
    };

    private static bool IsTransient(Exception exception) => exception
        is HttpRequestException
        or OperationCanceledException
        or SyncException { Message: GoogleMessages.Unreachable or GoogleMessages.NoResponse or GoogleMessages.ServerError or GoogleMessages.TooManyRequests };

    private void SetQuarantine(SyncQuarantineModel quarantine, bool broadcast)
    {
        var settings = _coordinator.Settings();
        bool changed;
        lock (_lock)
        {
            changed = !SameQuarantine(_quarantine, quarantine);
            _quarantine = quarantine;
            _pendingUrls = settings.PendingUrls;
        }

        if (changed && broadcast)
        {
            _options.Broadcast(new { type = "sync.quarantine", quarantine });
        }
    }

    private static bool SameQuarantine(SyncQuarantineModel current, SyncQuarantineModel next) =>
        string.Equals(JsonSerializer.Serialize(current, HostBridge.JsonOptions), JsonSerializer.Serialize(next, HostBridge.JsonOptions), StringComparison.Ordinal);

    private SessionModel? ReadSession()
    {
        var path = Path.Combine(_options.DataDirectory, SyncBackupStore.SessionFileName);
        try
        {
            var session = File.Exists(path) ? JsonSerializer.Deserialize<SessionModel>(File.ReadAllText(path), SessionRepository.JsonOptions) : null;
            return session is not null && SessionValidator.Validate(session).IsValid ? session : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private void ForgetStableMarker()
    {
        if (Rescue is null && _marker.Read() is { IsStable: true })
        {
            _marker.Delete();
        }
    }

    private CancellationToken ConnectionToken()
    {
        lock (_lock)
        {
            return _connection.Token;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            if (_disposed)
            {
                return;
            }

            _disposed = true;
            _connection.Cancel();
            _connecting?.Cancel();
        }

        _registryTimer.Dispose();
        _sendTimer.Dispose();
        _markerTimer.Dispose();
        _previewTimer.Dispose();
        _queue.Drain(DrainTimeout);
        if (Rescue is null && _marker.Read() is { Phase: SyncRescuePhase.Saved })
        {
            _marker.Delete();
        }

        _http.Dispose();
    }
}
