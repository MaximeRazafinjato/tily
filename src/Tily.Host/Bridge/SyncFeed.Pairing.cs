using Tily.Core.Sync;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;

namespace Tily.Host.Bridge;

public sealed partial class SyncFeed
{
    private static readonly TimeSpan PairingPollInterval = TimeSpan.FromSeconds(3);

    private SyncPairingSessionModel? _pairing;
    private SyncPairingRequestModel? _pairingRequest;
    private SyncPairingJoinModel? _joining;
    private SyncFeedPhase _phaseBeforeJoining = SyncFeedPhase.NeedsPairing;
    private SyncJoinReviewModel? _joinReview;
    private CancellationTokenSource? _polling;

    private object? PairingState()
    {
        if (_pairing is { } pairing)
        {
            return new { code = pairing.Code, expiresAt = pairing.ExpiresAt };
        }

        return _joining is { } joining ? new { expiresAt = joining.ExpiresAt, fingerprint = joining.Fingerprint } : null;
    }

    private Task StartPairingAsync(CancellationToken token)
    {
        RequireReady();
        var session = _engine.StartPairing();
        var polling = StartPolling();
        lock (_lock)
        {
            _pairing = session;
            _pairingRequest = null;
        }

        _ = Task.Run(() => PollDepositsAsync(session, polling));
        return Task.CompletedTask;
    }

    private async Task PollDepositsAsync(SyncPairingSessionModel session, CancellationToken polling)
    {
        while (await WaitPollAsync(polling))
        {
            SyncPairingRequestModel? request = null;
            await RunAsync(null, false, async token =>
            {
                if (!IsCurrentPairing(session))
                {
                    return;
                }

                try
                {
                    request = await _engine.PollDepositAsync(session, token);
                }
                catch (SyncException exception) when (!IsTransient(exception))
                {
                    ForgetPairing(session);
                    throw;
                }
            }, false);
            if (!IsCurrentPairing(session))
            {
                return;
            }

            if (request is not null)
            {
                lock (_lock)
                {
                    _pairingRequest = request;
                }

                _options.PostMain(new { type = "sync.pairingRequest", id = request.Id, name = request.Name, fingerprint = request.Fingerprint });
                _options.Activate();
                PostState();
                return;
            }
        }
    }

    private async Task ConfirmPairingAsync(string? id, bool confirmed, CancellationToken token)
    {
        SyncPairingSessionModel? session;
        SyncPairingRequestModel? request;
        lock (_lock)
        {
            session = _pairing;
            request = _pairingRequest;
            _pairing = null;
            _pairingRequest = null;
        }

        StopPolling();
        if (session is null || request is null || !string.Equals(request.Id, id, StringComparison.Ordinal))
        {
            return;
        }

        var heads = confirmed
            ? (await _engine.VersionsAsync(token)).Categories.ToDictionary(entry => entry.Key, entry => entry.Value.Version)
            : new Dictionary<SyncCategory, long>();
        await _engine.ConfirmPairingAsync(session, request, confirmed, heads, token);
        if (confirmed)
        {
            ObserveRegistry(await _engine.RefreshRegistryAsync(token));
        }
    }

    private async Task JoinByCodeAsync(string? code, CancellationToken token)
    {
        RequireJoinable();
        var join = await _engine.DepositAsync(code ?? string.Empty, _coordinator.Settings().DeviceName, token);
        var polling = StartPolling();
        lock (_lock)
        {
            _phaseBeforeJoining = _phase;
            _joining = join;
            _phase = SyncFeedPhase.Pairing;
        }

        _ = Task.Run(() => PollRepliesAsync(join, polling));
    }

    private async Task PollRepliesAsync(SyncPairingJoinModel join, CancellationToken polling)
    {
        while (await WaitPollAsync(polling))
        {
            var joined = false;
            await RunAsync(null, false, async token =>
            {
                if (!IsCurrentJoin(join))
                {
                    return;
                }

                SyncPairingResultModel? result;
                try
                {
                    result = await _engine.PollReplyAsync(join, token);
                }
                catch (SyncException)
                {
                    LeaveJoin();
                    throw;
                }

                if (result is null)
                {
                    return;
                }

                lock (_lock)
                {
                    _joining = null;
                }

                var minimum = result.Heads.Where(entry => entry.Value >= 1).ToDictionary(entry => SyncCategories.Id(entry.Key), entry => entry.Value);
                joined = true;
                await JoinedAsync(result.Genesis, minimum, token);
            }, false);
            if (joined)
            {
                PostState();
                return;
            }

            if (!IsCurrentJoin(join))
            {
                return;
            }
        }
    }

    private async Task CancelPairingAsync(CancellationToken token)
    {
        StopPairing();
        if (IsConnected)
        {
            await _engine.CancelPairingAsync(token);
        }
    }

    private async Task PrepareJoinAsync(SyncJoinMethod method, string? secret, CancellationToken token)
    {
        RequireJoinable();
        var review = await _engine.PrepareJoinAsync(new SyncJoinSecretModel(method, secret ?? string.Empty), token);
        lock (_lock)
        {
            _joinReview = review;
        }

        _options.PostMain(new
        {
            type = "sync.joinReview",
            review = new
            {
                method = review.Method,
                devices = review.Devices.Select(DeviceOf).ToList(),
                removals = review.Removals.Select(removal => new { name = removal.Name, at = removal.At }).ToList()
            }
        });
    }

    private async Task CompleteJoinAsync(bool confirmed, CancellationToken token)
    {
        SyncJoinReviewModel? review;
        lock (_lock)
        {
            review = _joinReview;
            _joinReview = null;
        }

        if (review is null || !confirmed)
        {
            return;
        }

        RequireJoinable();
        await _engine.CompleteJoinAsync(review, _coordinator.Settings().DeviceName, token);
        await JoinedAsync(_engine.GenesisHash()!, new Dictionary<string, long>(), token);
    }

    private async Task JoinedAsync(string genesis, IReadOnlyDictionary<string, long> minimum, CancellationToken token)
    {
        _coordinator.Change(current => current.WithGenesis(genesis) with { Enabled = true, Minimum = minimum });
        ObserveRegistry(await _engine.RefreshRegistryAsync(token));
        SetPhase(SyncFeedPhase.Ready);
        await FetchCoreAsync(false, token);
    }

    private async Task SetPassphraseAsync(string? passphrase, CancellationToken token)
    {
        RequireReady();
        var rotation = await _coordinator.RotateAsync(_options.Settings(), export => _engine.SetPassphraseAsync(passphrase ?? string.Empty, _coordinator.Settings().Account?.Email, export, token), token);
        lock (_lock)
        {
            _suggestPassphrase = false;
        }

        Rotated(rotation);
        ObserveRegistry(await _engine.RefreshRegistryAsync(token));
    }

    private async Task RenewRecoveryKeyAsync(CancellationToken token)
    {
        RequireReady();
        var rotation = await _coordinator.RotateAsync(_options.Settings(), export => _engine.RenewRecoveryKeyAsync(export, token), token);
        Rotated(rotation);
        ObserveRegistry(await _engine.RefreshRegistryAsync(token));
    }

    private async Task RemoveDeviceAsync(string? deviceId, CancellationToken token)
    {
        RequireReady();
        if (string.Equals(deviceId, _keys.Load()?.DeviceId, StringComparison.Ordinal))
        {
            await DisconnectAsync(false, true, token);
            return;
        }

        var passphraseDefined = _registry?.PassphraseDefined ?? false;
        var rotation = await _coordinator.RotateAsync(_options.Settings(), export => _engine.RemoveDeviceAsync(deviceId ?? string.Empty, export, token), token);
        _coordinator.Change(current => current with { DeviceNotices = current.DeviceNotices.Where(notice => !string.Equals(notice.Id, deviceId, StringComparison.OrdinalIgnoreCase)).ToList() });
        lock (_lock)
        {
            _suggestPassphrase = passphraseDefined;
            _suggestRevokeAccess = !FakeDrive;
        }

        Rotated(rotation);
        ObserveRegistry(await _engine.RefreshRegistryAsync(token));
    }

    private async Task RenameAsync(string? name, CancellationToken token)
    {
        RequireReady();
        var trimmed = name?.Trim() ?? string.Empty;
        await _engine.RenameAsync(trimmed, token);
        _coordinator.Change(current => current with { DeviceName = trimmed });
        ObserveRegistry(await _engine.RefreshRegistryAsync(token));
    }

    private void Rotated(SyncRotationModel rotation)
    {
        if (rotation.RecoveryKey is { } recoveryKey)
        {
            _options.PostMain(new { type = "sync.recoveryKey", key = recoveryKey });
        }

        foreach (var warning in rotation.Warnings)
        {
            _options.PostMain(new { type = "sync.warning", message = warning });
        }
    }

    private void RequireJoinable()
    {
        RequireConnected();
        if (PhaseIs(SyncFeedPhase.Ready))
        {
            throw new SyncException(SyncFeedMessages.AlreadyPaired);
        }
    }

    private CancellationToken StartPolling()
    {
        var polling = CancellationTokenSource.CreateLinkedTokenSource(ConnectionToken());
        lock (_lock)
        {
            _polling?.Cancel();
            _polling = polling;
        }

        return polling.Token;
    }

    private void StopPolling()
    {
        lock (_lock)
        {
            _polling?.Cancel();
            _polling = null;
        }
    }

    private void StopPairing()
    {
        StopPolling();
        lock (_lock)
        {
            _pairing = null;
            _pairingRequest = null;
            _joinReview = null;
            if (_joining is not null)
            {
                _joining = null;
                _phase = _phaseBeforeJoining;
            }
        }
    }

    private void ForgetPairing(SyncPairingSessionModel session)
    {
        lock (_lock)
        {
            if (ReferenceEquals(_pairing, session))
            {
                _pairing = null;
                _pairingRequest = null;
            }
        }
    }

    private void LeaveJoin()
    {
        lock (_lock)
        {
            if (_joining is not null)
            {
                _joining = null;
                _phase = _phaseBeforeJoining;
            }
        }
    }

    private bool IsCurrentPairing(SyncPairingSessionModel session)
    {
        lock (_lock)
        {
            return ReferenceEquals(_pairing, session) && _pairingRequest is null;
        }
    }

    private bool IsCurrentJoin(SyncPairingJoinModel join)
    {
        lock (_lock)
        {
            return ReferenceEquals(_joining, join);
        }
    }

    private static async Task<bool> WaitPollAsync(CancellationToken polling)
    {
        try
        {
            await Task.Delay(PairingPollInterval, polling);
            return true;
        }
        catch (OperationCanceledException)
        {
            return false;
        }
    }
}
