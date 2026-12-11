using Tily.Core.Context;
using Tily.Core.Sync;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Google;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Store;

namespace Tily.Host.Bridge;

public sealed partial class SyncFeed
{
    private CancellationTokenSource _connection = new();
    private CancellationTokenSource? _connecting;
    private string? _refreshToken;

    private bool FakeDrive => _options.FakeDriveDirectory is not null;

    private bool Available => FakeDrive || _options.Client.IsConfigured;

    private bool IsConnected => _store.Current is not null;

    private void OpenStoredConnection()
    {
        if (FakeDrive)
        {
            if (_coordinator.Settings().Account is not null)
            {
                _store.Current = new FolderSyncStore(_options.FakeDriveDirectory!);
            }

            return;
        }

        if (_options.Client.IsConfigured && _tokens.Load() is { } refreshToken)
        {
            UseGoogle(refreshToken);
        }
    }

    private GoogleDriveStore UseGoogle(string refreshToken)
    {
        var drive = new GoogleDriveStore(_http, token => _oauth.AccessTokenAsync(refreshToken, token), _oauth.ForgetAccessToken);
        lock (_lock)
        {
            _refreshToken = refreshToken;
        }

        _store.Current = drive;
        return drive;
    }

    private void Connect()
    {
        RequireAvailable();
        var connecting = new CancellationTokenSource();
        lock (_lock)
        {
            _connecting?.Cancel();
            _connecting = connecting;
        }

        if (!IsConnected)
        {
            SetPhase(SyncFeedPhase.Connecting);
            PostState();
        }

        RunInBackground(null, false, token => ConnectAsync(connecting.Token, token));
    }

    private void CancelConnect()
    {
        lock (_lock)
        {
            _connecting?.Cancel();
        }
    }

    private async Task ConnectAsync(CancellationToken cancelled, CancellationToken token)
    {
        try
        {
            if (!IsConnected)
            {
                using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancelled, token);
                var account = await OpenAsync(linked.Token);
                _coordinator.Change(current => current with { Account = account, DisconnectReason = null });
            }

            await InspectAsync(token);
        }
        catch (OperationCanceledException) when (cancelled.IsCancellationRequested && !token.IsCancellationRequested)
        {
        }
        finally
        {
            lock (_lock)
            {
                if (_phase == SyncFeedPhase.Connecting)
                {
                    _phase = SyncFeedPhase.Disconnected;
                }
            }
        }
    }

    private async Task<SyncAccountModel> OpenAsync(CancellationToken token)
    {
        if (FakeDrive)
        {
            _store.Current = new FolderSyncStore(_options.FakeDriveDirectory!);
            return new SyncAccountModel(null, SyncFeedMessages.FakeAccountName);
        }

        using var receiver = GoogleLoopbackReceiver.Start();
        var pkce = GooglePkce.New();
        LocalActions.OpenLink(_oauth.AuthorizationUrl(receiver.RedirectUri, pkce));
        var code = await receiver.ReceiveCodeAsync(pkce.State, token);
        var tokens = await _oauth.ExchangeAsync(code, receiver.RedirectUri, pkce.Verifier, token);
        _tokens.Save(tokens.RefreshToken);
        var drive = UseGoogle(tokens.RefreshToken);
        _options.Activate();
        try
        {
            var account = await drive.AccountAsync(token);
            return new SyncAccountModel(account?.Email, account?.Name);
        }
        catch (Exception exception) when (exception is SyncException or HttpRequestException)
        {
            return new SyncAccountModel(null, null);
        }
    }

    private async Task InspectAsync(CancellationToken token)
    {
        lock (_lock)
        {
            _inspected = true;
        }

        var status = await _engine.InspectAsync(token);
        if (status.Registry is { } registry)
        {
            ObserveRegistry(registry);
        }

        ApplyStatus(status.Status);
    }

    private void InspectIfNeeded()
    {
        bool inspect;
        lock (_lock)
        {
            inspect = !_inspected && _phase is not (SyncFeedPhase.Connecting or SyncFeedPhase.Pairing or SyncFeedPhase.Unavailable);
        }

        if (inspect && IsConnected)
        {
            RunInBackground(null, false, InspectAsync);
        }
    }

    private async Task ActivateAsync(string? requestedName, CancellationToken token)
    {
        if (!IsConnected)
        {
            return;
        }

        var name = string.IsNullOrWhiteSpace(requestedName) ? _coordinator.Settings().DeviceName : _coordinator.UseDeviceName(requestedName.Trim());
        var status = await _engine.InspectAsync(token);
        if (status.Status != SyncRemoteStatus.Empty)
        {
            if (status.Registry is { } registry)
            {
                ObserveRegistry(registry);
            }

            ApplyStatus(status.Status);
            return;
        }

        if (_keys.Exists)
        {
            await _engine.ForgetAsync(token);
        }

        await BecomeFirstAsync(name, token);
    }

    private async Task ResetAsync(CancellationToken token)
    {
        RequireConnected();
        StopPairing();
        await _engine.ResetAsync(token);
        _coordinator.Change(current => current with { Alerts = [], DeviceNotices = [] });
        await BecomeFirstAsync(_coordinator.Settings().DeviceName, token);
    }

    private async Task BecomeFirstAsync(string name, CancellationToken token)
    {
        var recoveryKey = await _engine.ActivateAsync(name, token);
        _coordinator.Change(current => current.WithGenesis(_engine.GenesisHash()!) with { Enabled = true, DeviceName = name, Minimum = new Dictionary<string, long>() });
        _options.PostMain(new { type = "sync.recoveryKey", key = recoveryKey });
        ObserveRegistry(await _engine.RefreshRegistryAsync(token));
        SetPhase(SyncFeedPhase.Ready);
        await SendCoreAsync(false, false, token);
    }

    private async Task RepublishAsync(CancellationToken token)
    {
        RequireConnected();
        await _coordinator.RepublishAsync(_options.Settings(), token);
        ObserveRegistry(await _engine.RefreshRegistryAsync(token));
        SetPhase(SyncFeedPhase.Ready);
    }

    private async Task DisconnectAsync(bool erase, bool removeThisPc, CancellationToken token)
    {
        StopPairing();
        if (IsConnected)
        {
            if (removeThisPc && _engine.GenesisHash() is not null && _keys.Load() is { } keys)
            {
                await _coordinator.RotateAsync(_options.Settings(), export => _engine.RemoveDeviceAsync(keys.DeviceId, export, token), token);
            }

            if (erase)
            {
                await _store.DeleteAllAsync(token);
                await _engine.ForgetAsync(token);
                await RevokeQuietlyAsync(token);
            }
        }

        _coordinator.Change(current => current with { Enabled = false, Account = null, DisconnectReason = null });
        Disconnected(erase || removeThisPc);
    }

    private async Task RevokeAccessAsync(CancellationToken token)
    {
        StopPairing();
        var refreshToken = RefreshToken();
        if (refreshToken is not null)
        {
            await _oauth.RevokeAsync(refreshToken, token);
        }

        _coordinator.Change(current => current with { Account = null, DisconnectReason = null });
        Disconnected(false);
    }

    private async Task RevokeQuietlyAsync(CancellationToken token)
    {
        if (RefreshToken() is not { } refreshToken)
        {
            return;
        }

        try
        {
            await _oauth.RevokeAsync(refreshToken, token);
        }
        catch (Exception exception) when (exception is SyncException or HttpRequestException)
        {
            _options.PostMain(new { type = "sync.warning", message = GoogleMessages.RevokeFailed });
        }
    }

    private void Revoked()
    {
        StopPairing();
        _coordinator.Change(current => current with { Account = null, DisconnectReason = SyncDisconnectReason.Revoked });
        Disconnected(false);
    }

    private void Disconnected(bool forgetRegistry)
    {
        _tokens.Delete();
        _oauth.ForgetAccessToken();
        _store.Current = null;
        _registryTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _sendTimer.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        ForgetPreview();
        lock (_lock)
        {
            _refreshToken = null;
            _phase = Available ? SyncFeedPhase.Disconnected : SyncFeedPhase.Unavailable;
            _inspected = false;
            _conflicts = [];
            _suggestPassphrase = false;
            _suggestRevokeAccess = false;
            if (forgetRegistry)
            {
                _registry = null;
            }
        }
    }

    private string? RefreshToken()
    {
        lock (_lock)
        {
            return _refreshToken;
        }
    }

    private void RequireAvailable()
    {
        if (!Available)
        {
            throw new SyncException(SyncMessages.Unavailable);
        }
    }

    private void RequireConnected()
    {
        if (!IsConnected)
        {
            throw new SyncException(SyncFeedMessages.NotConnected);
        }
    }

    private void RequireReady()
    {
        RequireConnected();
        if (!PhaseIs(SyncFeedPhase.Ready))
        {
            throw new SyncException(SyncFeedMessages.NotReady);
        }
    }
}
