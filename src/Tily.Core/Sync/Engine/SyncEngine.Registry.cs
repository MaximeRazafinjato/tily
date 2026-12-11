using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    public async Task<SyncRegistryUpdateModel> RefreshRegistryAsync(CancellationToken token)
    {
        var state = await RefreshStateAsync(token);
        return Report(state);
    }

    private async Task<SyncEngineStateModel> MemberStateAsync(CancellationToken token)
    {
        var state = _state ?? await RefreshStateAsync(token);
        return state.Removed ? throw new SyncRemoteStateException(SyncRemoteStatus.ThisRemoved, SyncMessages.DeviceRemoved) : state;
    }

    private async Task<SyncEngineStateModel> FreshMemberStateAsync(CancellationToken token)
    {
        _state = null;
        return await MemberStateAsync(token);
    }

    private async Task<SyncEngineStateModel> RefreshStateAsync(CancellationToken token)
    {
        _state = null;
        var local = registry.Load() ?? throw new SyncException(SyncEngineMessages.NotPaired);
        var device = keys.Load() ?? throw new SyncRemoteStateException(SyncRemoteStatus.KeysLost, SyncMessages.KeysLost);
        var localFile = new SyncRegistryFileModel { Format = SyncJson.CurrentFormat, Entries = local.Entries, Endorsements = local.Endorsements };
        var localCheck = SyncRegistryChain.VerifyFromTrusted(localFile, local, SyncEngineKeys.Of(device), device.DeviceId);
        if (localCheck.ThisDeviceRemoved)
        {
            return new SyncEngineStateModel(localFile, localCheck, device);
        }

        var candidates = await ReadTopRegistriesAsync(token)
            ?? throw new SyncRemoteStateException(SyncRemoteStatus.RemoteMissing, SyncMessages.RemoteMissing);
        var (file, verification) = await SelectAsync(
            candidates,
            (candidate, known) => VerifyFromLocal(candidate, local, known, device.DeviceId),
            device,
            true,
            token);

        if (verification.ThisDeviceRemoved)
        {
            var removed = Truncated(file, verification);
            SaveRegistry(removed, verification.HeadHash!, local);
            keys.ForgetDataKeys();
            return new SyncEngineStateModel(removed, verification, device);
        }

        var state = await WithHeadKeyAsync(
            new SyncEngineStateModel(file, verification, device),
            known => VerifyFromLocal(file, local, known, device.DeviceId),
            token);
        if (!string.Equals(state.HeadHash, local.HeadHash, StringComparison.Ordinal))
        {
            SaveRegistry(file, state.HeadHash, local);
        }

        _state = state;
        return state;
    }

    private static SyncRegistryVerificationModel VerifyFromLocal(SyncRegistryFileModel remote, SyncLocalRegistryModel local, SyncDataKeysModel known, string deviceId)
    {
        var result = SyncRegistryChain.VerifyFromTrusted(remote, local, known, deviceId);
        var sequence = local.Entries.Count - 1;
        if (!result.Diverged || sequence < 1 || remote.Entries.Count <= sequence || !LostRaceIsHarmless(local)
            || string.CompareOrdinal(SyncRegistryChain.HashOf(remote.Entries[sequence]), local.HeadHash) >= 0)
        {
            return result;
        }

        var parent = new SyncLocalRegistryModel(local.Entries.Take(sequence).ToList(), local.Endorsements, SyncRegistryChain.HashOf(local.Entries[sequence - 1]));
        var adopted = SyncRegistryChain.VerifyFromTrusted(remote, parent, known, deviceId);
        return adopted.IsValid ? adopted : result;
    }

    private static bool LostRaceIsHarmless(SyncLocalRegistryModel local)
    {
        var head = SyncJson.Read<SyncRegistryEntryModel>(SyncBase64.Decode(local.Entries[^1].Payload, SyncRegistryChain.MaxPayloadBytes));
        return SyncEnums.TryParse<SyncRegistryKind>(head.Kind, out var kind) && kind is SyncRegistryKind.Pair or SyncRegistryKind.Join or SyncRegistryKind.Rename;
    }

    private async Task<SyncEngineStateModel> AnchoredStateAsync(int sequence, string headHash, SyncDeviceKeysModel device, bool member, CancellationToken token)
    {
        var candidates = await ReadTopRegistriesAsync(token) ?? throw new SyncException(SyncEngineMessages.NothingToJoin);
        var deviceId = member ? device.DeviceId : null;
        var (file, verification) = await SelectAsync(
            candidates,
            (candidate, known) => SyncRegistryChain.VerifyFromAnchor(candidate, sequence, headHash, known, deviceId),
            device,
            member,
            token);
        if (member && !SyncRegistryRules.Contains(verification.Head!.Devices, device.DeviceId))
        {
            throw new SyncRemoteStateException(SyncRemoteStatus.ThisRemoved, SyncMessages.DeviceRemoved);
        }

        var state = new SyncEngineStateModel(file, verification, device);
        return member
            ? await WithHeadKeyAsync(state, known => SyncRegistryChain.VerifyFromAnchor(file, sequence, headHash, known, deviceId), token)
            : state;
    }

    private async Task<(SyncRegistryFileModel File, SyncRegistryVerificationModel Verification)> SelectAsync(
        IReadOnlyList<SyncRegistryFileModel> candidates,
        Func<SyncRegistryFileModel, SyncDataKeysModel, SyncRegistryVerificationModel> verify,
        SyncDeviceKeysModel device,
        bool rescue,
        CancellationToken token)
    {
        var results = new List<(SyncRegistryFileModel File, SyncRegistryVerificationModel Verification)>();
        foreach (var candidate in candidates)
        {
            var known = SyncEngineKeys.Of(device);
            var result = verify(candidate, known);
            if (rescue && result.MissingDataKeyId is { } missing)
            {
                var rescued = (await OpenKeyringUncheckedAsync(candidate, SyncKeyringCodec.DeviceRecipient(device.DeviceId), device.ExchangePrivate, token))
                    .Where(key => string.Equals(key.Id, missing, StringComparison.Ordinal) && string.Equals(SyncKeys.DataKeyIdOf(key.Key), missing, StringComparison.Ordinal))
                    .ToList();
                result = rescued.Count == 0 ? result : verify(candidate, SyncEngineKeys.Merge(known, rescued));
            }

            results.Add((candidate, result));
        }

        var valid = results.Where(result => result.Verification.IsValid).ToList();
        if (valid.Count > 0)
        {
            return valid.MinBy(result => result.Verification.HeadHash, StringComparer.Ordinal);
        }

        var diverged = results.FirstOrDefault(result => result.Verification.Diverged).Verification;
        if (diverged is not null)
        {
            throw new SyncRemoteStateException(SyncRemoteStatus.Diverged, diverged.Error!);
        }

        throw new SyncException(results.Select(result => result.Verification.Error).FirstOrDefault() ?? SyncMessages.RegistryInconsistent);
    }

    private async Task<SyncEngineStateModel> WithHeadKeyAsync(SyncEngineStateModel state, Func<SyncDataKeysModel, SyncRegistryVerificationModel> verify, CancellationToken token)
    {
        if (state.Device.DataKey(state.Head.DataKeyId) is not null)
        {
            return state;
        }

        var loaded = await OpenKeyringAsync(state.Verification, SyncKeyringCodec.DeviceRecipient(state.Device.DeviceId), state.Device.ExchangePrivate, token);
        var device = SyncEngineKeys.With(state.Device, loaded, state.Head.DataKeyId);
        var verification = verify(SyncEngineKeys.Of(device));
        if (!verification.IsValid)
        {
            throw new SyncException(verification.Error!);
        }

        keys.Save(device);
        return new SyncEngineStateModel(state.File, verification, device);
    }

    private async Task<IReadOnlyList<SyncRegistryFileModel>?> ReadTopRegistriesAsync(CancellationToken token)
    {
        var registries = SyncDriveNames.Registries(await store.ListAsync(token));
        if (registries.Count == 0)
        {
            return null;
        }

        var sequence = registries[0].Sequence;
        var files = new List<SyncRegistryFileModel>();
        foreach (var (_, remote) in registries.TakeWhile(candidate => candidate.Sequence == sequence))
        {
            if (await ReadAcceptedAsync(remote, MaxRegistryBytes, token) is { } bytes
                && Parsed<SyncRegistryFileModel>(bytes) is { } file
                && file.Entries.Count == sequence + 1)
            {
                files.Add(file);
            }
        }

        return files.Count > 0 ? files : throw new SyncException(SyncMessages.RegistryInconsistent);
    }

    private async Task<IReadOnlyList<SyncDataKeyModel>> OpenKeyringAsync(SyncRegistryVerificationModel verification, string recipient, byte[] exchangePrivate, CancellationToken token) =>
        OpenVerifiedKeyring(await KeyringsAsync(await store.ListAsync(token), verification.HeadHash!, token), verification, recipient, exchangePrivate);

    private async Task<IReadOnlyList<SyncDataKeyModel>> OpenKeyringUncheckedAsync(SyncRegistryFileModel remote, string recipient, byte[] exchangePrivate, CancellationToken token) =>
        OpenUncheckedKeyring(await KeyringsAsync(await store.ListAsync(token), SyncRegistryChain.HashOf(remote.Entries[^1]), token), recipient, exchangePrivate);

    private async Task<IReadOnlyList<SyncKeyringFileModel>> KeyringsAsync(IReadOnlyList<SyncRemoteFileModel> listing, string headHash, CancellationToken token) =>
        (await ReadNamedAsync<SyncKeyringFileModel>(listing, SyncDriveNames.Keyring(headHash), MaxKeyringBytes, token)).Select(keyring => keyring.Content).ToList();

    private static IReadOnlyList<SyncDataKeyModel> OpenVerifiedKeyring(IReadOnlyList<SyncKeyringFileModel> keyrings, SyncRegistryVerificationModel verification, string recipient, byte[] exchangePrivate)
    {
        var head = verification.Head!;
        var departed = DepartedSigner(verification.Chain);
        foreach (var file in keyrings)
        {
            try
            {
                var keyring = SyncKeyringCodec.Verify(file, head, verification.HeadHash!, departed);
                return OpenEnvelope(keyring, recipient, exchangePrivate);
            }
            catch (SyncException)
            {
            }
        }

        throw new SyncException(SyncMessages.Undecryptable);
    }

    private static IReadOnlyList<SyncDataKeyModel> OpenUncheckedKeyring(IReadOnlyList<SyncKeyringFileModel> keyrings, string recipient, byte[] exchangePrivate)
    {
        foreach (var file in keyrings)
        {
            try
            {
                var keyring = SyncJson.Read<SyncKeyringModel>(SyncBase64.Decode(file.Payload, SyncKeyringCodec.MaxPayloadBytes));
                return OpenEnvelope(keyring, recipient, exchangePrivate);
            }
            catch (SyncException)
            {
            }
        }

        return [];
    }

    private static IReadOnlyList<SyncDataKeyModel> OpenEnvelope(SyncKeyringModel keyring, string recipient, byte[] exchangePrivate)
    {
        var envelope = SyncKeyringCodec.EnvelopeFor(keyring, recipient) ?? throw new SyncException(SyncMessages.Undecryptable);
        var dataKey = SyncKeyWrap.Unwrap(exchangePrivate, envelope, keyring.DataKeyId);
        return [.. SyncKeyringCodec.OpenPrevious(keyring, dataKey), new SyncDataKeyModel(keyring.DataKeyId, dataKey)];
    }

    private static SyncRegistryDeviceModel? DepartedSigner(IReadOnlyList<SyncRegistryEntryModel> chain) =>
        chain is [.., var previous, var head] && !SyncRegistryRules.Contains(head.Devices, head.Signer)
            ? previous.Devices.FirstOrDefault(device => string.Equals(device.Id, head.Signer, StringComparison.Ordinal))
            : null;

    private static SyncRegistryFileModel Truncated(SyncRegistryFileModel file, SyncRegistryVerificationModel verification)
    {
        var count = verification.Chain.Count;
        return file with
        {
            Entries = file.Entries.Take(count).ToList(),
            Endorsements = file.Endorsements.Where(endorsement => endorsement.Sequence < count).ToList()
        };
    }
}
