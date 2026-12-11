using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;

namespace Tily.Host.Bridge;

public sealed partial class SyncFeed
{
    private const int MaxSecretLength = 1024;

    public void Handle(BridgeCommandModel command, WindowRole role, bool trusted)
    {
        if (!trusted)
        {
            throw new InvalidOperationException(SyncFeedMessages.UntrustedSource);
        }

        if (role != WindowRole.Main && !DetachedCommands.Contains(command.Type))
        {
            throw new InvalidOperationException(HostBridge.MainWindowOnly);
        }

        switch (command.Type)
        {
            case "sync.get":
                _queue.Enqueue(() =>
                {
                    InspectIfNeeded();
                    PostStateNow();
                });
                break;
            case "sync.connect":
                Connect();
                break;
            case "sync.cancelConnect":
                CancelConnect();
                break;
            case "sync.activate":
                Network(SyncFeedOperation.Sending, token => ActivateAsync(command.Name, token));
                break;
            case "sync.reset":
                Network(SyncFeedOperation.Rotating, ResetAsync);
                break;
            case "sync.republish":
                Network(SyncFeedOperation.Republishing, RepublishAsync);
                break;
            case "sync.disconnect":
                RunInBackground(SyncFeedOperation.Disconnecting, false, token => DisconnectAsync(command.Erase, command.RemoveThisPc, token));
                break;
            case "sync.revokeAccess":
                RunInBackground(SyncFeedOperation.Disconnecting, false, RevokeAccessAsync);
                break;
            case "sync.send":
                Network(SyncFeedOperation.Sending, token => SendCoreAsync(command.Confirmed, false, token));
                break;
            case "sync.receive":
                Network(SyncFeedOperation.Receiving, token => FetchCoreAsync(false, token));
                break;
            case "sync.accept":
                var applyMode = SyncCommandValues.Parse<SyncApplyMode>(command.Mode);
                Applying(() => Accept(command.Id, command.Validate, applyMode));
                break;
            case "sync.reject":
                TakePending(command.Id);
                break;
            case "sync.restore":
                Applying(() => Restore(command.Id));
                break;
            case "sync.rescue":
                Applying(() => AnswerRescue(command.Confirmed));
                break;
            case "sync.sessionApplied":
                _queue.Enqueue(() => SessionApplied(command.Request));
                break;
            case "sync.applyFailed":
                _queue.Enqueue(() => ApplyFailed(command.Request));
                break;
            case "sync.pairingStart":
                Network(null, StartPairingAsync);
                break;
            case "sync.pairingConfirm":
                Network(command.Confirmed ? SyncFeedOperation.Pairing : null, token => ConfirmPairingAsync(command.Id, command.Confirmed, token));
                break;
            case "sync.pairingJoin":
                Network(SyncFeedOperation.Pairing, token => JoinByCodeAsync(command.Code, token));
                break;
            case "sync.pairingCancel":
                StopPairing();
                Network(null, CancelPairingAsync);
                break;
            case "sync.passphraseSet":
                Network(SyncFeedOperation.Rotating, token => SetPassphraseAsync(Secret(command.Passphrase), token));
                break;
            case "sync.passphraseJoin":
                Network(SyncFeedOperation.Pairing, token => PrepareJoinAsync(SyncJoinMethod.Passphrase, Secret(command.Passphrase), token));
                break;
            case "sync.recoveryJoin":
                Network(SyncFeedOperation.Pairing, token => PrepareJoinAsync(SyncJoinMethod.Recovery, Secret(command.RecoveryKey), token));
                break;
            case "sync.joinConfirm":
                Network(command.Confirmed ? SyncFeedOperation.Pairing : null, token => CompleteJoinAsync(command.Confirmed, token));
                break;
            case "sync.recoveryRenew":
                Network(SyncFeedOperation.Rotating, RenewRecoveryKeyAsync);
                break;
            case "sync.copyRecoveryKey":
                _options.CopySecret(Secret(command.RecoveryKey));
                break;
            case "sync.saveRecoveryKey":
                var savedKey = Secret(command.RecoveryKey);
                _queue.Enqueue(() => _options.SaveRecoveryKey(savedKey, LocalOr(_coordinator.Settings, SyncSettingsModel.Default).DeviceName));
                break;
            case "sync.removeDevice":
                Network(SyncFeedOperation.Rotating, token => RemoveDeviceAsync(command.Id, token));
                break;
            case "sync.rename":
                Network(null, token => RenameAsync(command.Name, token));
                break;
            case "sync.setMode":
                var mode = SyncCommandValues.Parse<SyncMode>(command.Mode);
                Local(() => _coordinator.Change(current => current.Mode == mode ? current : current with { Mode = mode }));
                break;
            case "sync.setCategories":
                var categories = command.Categories ?? throw new InvalidOperationException(SyncFeedMessages.InvalidValue);
                Local(() => _coordinator.SetCategories(categories));
                break;
            case "sync.acknowledgeDevice":
                Local(() => _coordinator.Change(current => current with { DeviceNotices = current.DeviceNotices.Where(notice => !string.Equals(notice.Id, command.Id, StringComparison.OrdinalIgnoreCase)).ToList() }));
                break;
            case "sync.dismissAlert":
                var kind = SyncCommandValues.Parse<SyncAlertKind>(command.Kind);
                Local(() => _coordinator.Change(current => current with { Alerts = current.Alerts.Where(alert => alert.Kind != kind).ToList() }));
                break;
            case "sync.approveFolder":
                Local(() => _coordinator.ApproveFolder(command.Path ?? string.Empty));
                break;
            case "sync.forgetFolder":
                Local(() => _coordinator.ForgetFolder(command.Path ?? string.Empty));
                break;
            case "sync.validateAll":
                Local(() => SetQuarantine(_coordinator.ValidateAll(), true));
                break;
            case ReleaseCommand:
                var releaseKind = SyncCommandValues.Parse<SyncReleaseKind>(command.Kind);
                var id = command.Id ?? throw new InvalidOperationException(SyncFeedMessages.InvalidValue);
                _queue.Enqueue(() => SetQuarantine(_coordinator.Release(releaseKind, id), true));
                break;
            case InheritCommand:
                var successors = Successors(command.Successors);
                _queue.Enqueue(() => SetQuarantine(_coordinator.Inherit(successors), true));
                break;
            default:
                throw new InvalidOperationException(SyncFeedMessages.UnknownCommand(command.Type));
        }
    }

    private void Network(SyncFeedOperation? busy, Func<CancellationToken, Task> work)
    {
        RequireAvailable();
        RunInBackground(busy, false, work);
    }

    private void Applying(Action apply) => _queue.Enqueue(() =>
    {
        lock (_lock)
        {
            _busy = SyncFeedOperation.Applying;
            _error = null;
        }

        PostStateNow();
        try
        {
            apply();
        }
        catch (Exception exception)
        {
            SetError(MessageOf(exception));
        }
        finally
        {
            lock (_lock)
            {
                if (_busy == SyncFeedOperation.Applying)
                {
                    _busy = null;
                }
            }

            PostStateNow();
        }
    });

    private void Local(Action change) => _queue.Enqueue(() =>
    {
        SetError(null);
        change();
        PostStateNow();
    });

    private static Dictionary<SyncReleaseKind, IReadOnlyDictionary<string, string>> Successors(Dictionary<string, Dictionary<string, string>>? successors) =>
        (successors ?? throw new InvalidOperationException(SyncFeedMessages.InvalidValue))
            .ToDictionary(entry => SyncCommandValues.Parse<SyncReleaseKind>(entry.Key), entry => (IReadOnlyDictionary<string, string>)entry.Value);

    private static string Secret(string? value) =>
        value is { Length: > 0 and <= MaxSecretLength } ? value : throw new InvalidOperationException(SyncFeedMessages.InvalidValue);
}
