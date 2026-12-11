using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    private const int CommitAttempts = 2;

    private async Task<SyncCommitModel> CommitAsync(
        Func<CancellationToken, Task<SyncEngineStateModel>>? current,
        Func<SyncEngineStateModel?, SyncRegistryChangeModel> build,
        CancellationToken token)
    {
        var attempts = current is null ? 1 : CommitAttempts;
        for (var attempt = 0; attempt < attempts; attempt++)
        {
            var state = current is null ? null : await current(token);
            if (await TryCommitAsync(state, build(state), token) is { } committed)
            {
                return new SyncCommitModel(state, committed);
            }
        }

        _state = null;
        throw new SyncException(current is null ? SyncEngineMessages.AlreadyInitialized : SyncMessages.RegistryChanged);
    }

    private async Task<SyncEngineStateModel?> TryCommitAsync(SyncEngineStateModel? state, SyncRegistryChangeModel change, CancellationToken token)
    {
        var appended = SyncRegistryChain.Append(state?.File ?? EmptyRegistry, change.Entry, change.SigningPrivate, change.ProofKey);
        var file = change.Endorsements(appended);
        var sequence = change.Entry.Sequence;
        var headHash = SyncRegistryChain.HashOf(file.Entries[^1]);
        var known = SyncEngineKeys.Of(change.Device);
        var mine = VerifyCommitted(state, file, known);
        if (!mine.IsValid)
        {
            throw new SyncException(mine.Error!);
        }

        var keyring = KeyringOf(change.Entry, headHash, change.DataKey, change.Device, change.Entry.Signer, change.SigningPrivate);
        var keyringFile = await CreateJsonAsync(SyncDriveNames.Keyring(headHash), keyring, token);
        var registryFile = await CreateJsonAsync(SyncDriveNames.Registry(sequence), file, token);
        var wins = false;
        try
        {
            wins = await WinsAsync(state, sequence, registryFile, mine, known, token);
        }
        finally
        {
            if (!wins)
            {
                await store.DeleteAsync(registryFile.Id, token);
                await store.DeleteAsync(keyringFile.Id, token);
            }
        }

        if (!wins)
        {
            return null;
        }

        var member = state is not null && SyncRegistryRules.Contains(state.Head.Devices, change.Device.DeviceId);
        SaveRegistry(file, headHash, member ? registry.Load() : null);
        keys.Save(change.Device);
        var committed = new SyncEngineStateModel(file, mine, change.Device);
        _state = committed;
        await DeleteSupersededAsync(committed, token);
        return committed;
    }

    private async Task<bool> WinsAsync(
        SyncEngineStateModel? state,
        int sequence,
        SyncRemoteFileModel created,
        SyncRegistryVerificationModel mine,
        SyncDataKeysModel known,
        CancellationToken token)
    {
        var listing = await store.ListAsync(token);
        var others = listing.Where(file => file.Id != created.Id).ToList();
        var rivals = await ReadNamedAsync<SyncRegistryFileModel>(others, SyncDriveNames.Registry(sequence), MaxRegistryBytes, token);
        var verified = rivals
            .Where(rival => rival.Content.Entries.Count == sequence + 1)
            .Select(rival => VerifyCommitted(state, rival.Content, known))
            .Append(mine);
        return string.Equals(SyncRegistryChain.Winner(verified)?.HeadHash, mine.HeadHash, StringComparison.Ordinal);
    }

    private static SyncRegistryVerificationModel VerifyCommitted(SyncEngineStateModel? state, SyncRegistryFileModel file, SyncDataKeysModel known) =>
        state is null
            ? SyncRegistryChain.VerifyFromAnchor(file, 0, SyncRegistryChain.HashOf(file.Entries[0]), known)
            : SyncRegistryChain.VerifyFromAnchor(file, state.Head.Sequence, state.HeadHash, SyncEngineKeys.Merge(state.Keys, known.Keys));

    private async Task DeleteSupersededAsync(SyncEngineStateModel state, CancellationToken token)
    {
        var listing = await store.ListAsync(token);
        var olderKeyrings = state.File.Entries
            .Take(state.Head.Sequence)
            .Select(record => SyncDriveNames.Keyring(SyncRegistryChain.HashOf(record)))
            .ToHashSet(StringComparer.Ordinal);
        var olderRegistries = SyncDriveNames.Registries(listing)
            .Where(candidate => candidate.Sequence < state.Head.Sequence)
            .Select(candidate => candidate.File.Id);
        var superseded = listing.Where(file => olderKeyrings.Contains(file.Name)).Select(file => file.Id).Concat(olderRegistries).Distinct();
        foreach (var id in superseded.ToList())
        {
            await store.DeleteAsync(id, token);
        }
    }

    private static SyncKeyringFileModel KeyringOf(
        SyncRegistryEntryModel head,
        string headHash,
        byte[] dataKey,
        SyncDeviceKeysModel device,
        string signer,
        byte[] signingPrivate)
    {
        var dataKeyId = head.DataKeyId;
        var envelopes = head.Devices
            .Select(member => (Recipient: SyncKeyringCodec.DeviceRecipient(member.Id), Key: member.ExchangeKey))
            .Append((Recipient: SyncKeyringCodec.RecoveryRecipient, Key: head.Recovery.ExchangeKey));
        if (head.Passphrase is { } passphrase)
        {
            envelopes = envelopes.Append((Recipient: SyncKeyringCodec.PassphraseRecipient, Key: passphrase.ExchangeKey));
        }

        var previous = device.DataKeys
            .Where(key => !string.Equals(key.Id, dataKeyId, StringComparison.OrdinalIgnoreCase))
            .Select(key => new SyncDataKeyModel(key.Id, key.Key))
            .TakeLast(SyncDataKeysModel.MaxKeys)
            .ToList();
        var keyring = new SyncKeyringModel
        {
            Format = SyncJson.CurrentFormat,
            Signer = signer,
            RegistrySequence = head.Sequence,
            RegistryHead = headHash,
            DataKeyId = dataKeyId,
            Envelopes = envelopes
                .Select(envelope => SyncKeyWrap.Wrap(SyncPublicKeys.Import(envelope.Key, SyncKeyUse.Exchange), envelope.Recipient, dataKey, dataKeyId))
                .ToList(),
            Previous = SyncKeyringCodec.SealPrevious(dataKey, dataKeyId, previous)
        };
        return SyncKeyringCodec.Sign(keyring, signer, signingPrivate);
    }

    private SyncRegistryEntryModel NextEntry(
        SyncEngineStateModel state,
        SyncRegistryKind kind,
        string signer,
        byte[] dataKey,
        IReadOnlyList<SyncRegistryDeviceModel> devices,
        IReadOnlyList<SyncDeviceNameModel> names,
        SyncSecretKeysModel recovery,
        SyncPassphraseKeysModel? passphrase)
    {
        var sequence = state.Head.Sequence + 1;
        return new SyncRegistryEntryModel
        {
            Format = SyncJson.CurrentFormat,
            Sequence = sequence,
            Previous = state.HeadHash,
            Kind = SyncEnums.Name(kind),
            Signer = signer,
            At = time.GetUtcNow(),
            DataKeyId = SyncKeys.DataKeyIdOf(dataKey),
            Devices = devices,
            Names = SyncRegistryNames.Seal(dataKey, sequence, names),
            Recovery = recovery,
            Passphrase = passphrase
        };
    }

    private static IReadOnlyList<SyncDeviceNameModel> NamesOf(SyncEngineStateModel state) =>
        SyncRegistryRules.Names(state.Head, state.Keys) ?? throw new SyncException(SyncMessages.Undecryptable);
}
