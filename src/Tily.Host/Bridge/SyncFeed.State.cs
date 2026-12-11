using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;

namespace Tily.Host.Bridge;

public sealed partial class SyncFeed
{
    private SyncFeedPhase _phase = SyncFeedPhase.Disconnected;
    private SyncFeedOperation? _busy;
    private string? _error;
    private SyncRegistryUpdateModel? _registry;
    private IReadOnlyList<SyncCategory> _conflicts = [];
    private bool _suggestPassphrase;
    private bool _suggestRevokeAccess;
    private bool _inspected;

    private bool PhaseIs(SyncFeedPhase phase)
    {
        lock (_lock)
        {
            return _phase == phase;
        }
    }

    private void SetPhase(SyncFeedPhase phase)
    {
        lock (_lock)
        {
            _phase = phase;
        }

        if (phase == SyncFeedPhase.Ready && IsConnected)
        {
            _registryTimer.Change(RegistryCheckPeriod, RegistryCheckPeriod);
        }
    }

    private void SetBusy(SyncFeedOperation? busy, bool clearError)
    {
        lock (_lock)
        {
            _busy = busy;
            if (clearError)
            {
                _error = null;
            }
        }

        if (clearError)
        {
            PostState();
        }
    }

    private void SetError(string? error)
    {
        lock (_lock)
        {
            _error = error;
        }
    }

    private SyncFeedPhase InitialPhase()
    {
        if (!Available)
        {
            return SyncFeedPhase.Unavailable;
        }

        if (!IsConnected)
        {
            return SyncFeedPhase.Disconnected;
        }

        return _coordinator.Settings().Enabled && _engine.GenesisHash() is not null && _keys.Exists ? SyncFeedPhase.Ready : SyncFeedPhase.Disconnected;
    }

    private void ApplyStatus(SyncRemoteStatus status)
    {
        SetPhase(status switch
        {
            SyncRemoteStatus.Empty => SyncFeedPhase.Disconnected,
            SyncRemoteStatus.Initialized => SyncFeedPhase.NeedsPairing,
            SyncRemoteStatus.Paired => SyncFeedPhase.Ready,
            SyncRemoteStatus.ThisRemoved => SyncFeedPhase.Removed,
            SyncRemoteStatus.KeysLost => SyncFeedPhase.KeysLost,
            SyncRemoteStatus.RemoteMissing => SyncFeedPhase.RemoteMissing,
            _ => SyncFeedPhase.Diverged
        });
        if (status == SyncRemoteStatus.Paired)
        {
            _coordinator.Change(current => current.Enabled ? current : current with { Enabled = true });
        }

        if (status == SyncRemoteStatus.Diverged)
        {
            Alert(SyncAlertKind.Diverged);
        }
    }

    private void Alert(SyncAlertKind kind)
    {
        var now = DateTimeOffset.UtcNow;
        _coordinator.Change(current => current with { Alerts = current.Alerts.Where(alert => alert.Kind != kind).Append(new SyncAlertModel(kind, now)).ToList() });
        _options.PostMain(new { type = "sync.alert", kind });
    }

    private void ObserveRegistry(SyncRegistryUpdateModel registry)
    {
        lock (_lock)
        {
            _registry = registry;
            _inspected = true;
        }

        foreach (var notice in _coordinator.ObserveRegistry(registry))
        {
            _options.PostMain(new { type = "sync.deviceAdded", device = NoticeOf(notice) });
        }

        if (registry.ThisDeviceRemoved)
        {
            SetPhase(SyncFeedPhase.Removed);
        }
    }

    private void PostState() => _queue.Enqueue(PostStateNow);

    private void PostStateNow()
    {
        try
        {
            PostSnapshot(LocalOr(_coordinator.Settings, SyncSettingsModel.Default), LocalOr<IReadOnlyList<SyncBackupModel>>(_backups.List, []));
        }
        catch (Exception exception)
        {
            _options.PostMain(new { type = "sync.warning", message = MessageOf(exception) });
        }
    }

    private T LocalOr<T>(Func<T> read, T fallback)
    {
        try
        {
            return read();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            SetError(SyncFeedMessages.LocalFiles);
            return fallback;
        }
    }

    private void PostSnapshot(SyncSettingsModel sync, IReadOnlyList<SyncBackupModel> backups)
    {
        var connected = IsConnected;
        var detached = _options.DetachedWindows();
        lock (_lock)
        {
            var device = _registry?.Devices.FirstOrDefault(candidate => candidate.Current) is { } current ? DeviceOf(current) : LocalDevice(sync);
            var deviceId = device?.Id;
            var accepted = sync.Accepted.Values.ToList();
            _options.PostMain(new
            {
                type = "sync.state",
                phase = _phase,
                busy = _busy,
                error = _error,
                fakeDrive = FakeDrive,
                disconnectReason = sync.DisconnectReason,
                account = connected ? new { email = sync.Account?.Email, name = sync.Account?.Name } : null,
                enabled = sync.Enabled,
                mode = sync.Mode,
                categories = SyncCategories.All.ToDictionary(SyncCategories.Id, sync.Categories.IsChecked),
                device,
                devices = _registry?.Devices.Select(DeviceOf).ToList() ?? [],
                deviceNotices = sync.DeviceNotices.Select(NoticeOf).ToList(),
                passphrase = _registry?.PassphraseDefined ?? false,
                suggestPassphrase = _suggestPassphrase ? true : (bool?)null,
                suggestRevokeAccess = _suggestRevokeAccess ? true : (bool?)null,
                lastSent = accepted.Where(entry => entry.Emitter == deviceId).Select(entry => (DateTimeOffset?)entry.At).Max(),
                lastReceived = accepted.Where(entry => entry.Emitter != deviceId).Select(entry => (DateTimeOffset?)entry.At).Max(),
                conflicts = _conflicts.Select(SyncCategories.Id).ToList(),
                alerts = sync.Alerts.Select(alert => new { kind = alert.Kind, at = alert.At }).ToList(),
                backups = backups.Select(backup => new { id = backup.Id, at = backup.At, reason = backup.Reason, categories = backup.Categories.Select(SyncCategories.Id).ToList(), textOmitted = backup.TextOmitted ? true : (bool?)null }).ToList(),
                approvedFolders = sync.ApprovedFolders,
                quarantined = sync.Quarantine.ValidatableCount,
                quarantinedText = sync.Quarantine.TextPanes.Count,
                detachedWindows = detached,
                pairing = PairingState()
            });
        }
    }

    private SyncDeviceStateModel? LocalDevice(SyncSettingsModel sync)
    {
        try
        {
            if (_keys.Load() is not { } keys)
            {
                return null;
            }

            var fingerprint = SyncFingerprint.Of(SyncKeys.PublicKeyOf(keys.SigningPrivate, SyncKeyUse.Signing), SyncKeys.PublicKeyOf(keys.ExchangePrivate, SyncKeyUse.Exchange));
            return new SyncDeviceStateModel(keys.DeviceId, sync.DeviceName, fingerprint, null, null, true);
        }
        catch (Exception exception) when (exception is SyncException or IOException or UnauthorizedAccessException or System.Security.Cryptography.CryptographicException)
        {
            return null;
        }
    }

    private static SyncDeviceStateModel DeviceOf(SyncDeviceInfoModel device) =>
        new(device.Id, device.Name, device.Fingerprint, device.AddedAt, device.Method, device.Current ? true : null);

    private static object NoticeOf(SyncDeviceNoticeModel notice) =>
        new { id = notice.Id, name = notice.Name, fingerprint = notice.Fingerprint, addedAt = notice.At, method = notice.Method };

    private sealed record SyncDeviceStateModel(string Id, string Name, string Fingerprint, DateTimeOffset? AddedAt, Tily.Core.Sync.Registry.SyncJoinMethod? Method, bool? Current);
}
