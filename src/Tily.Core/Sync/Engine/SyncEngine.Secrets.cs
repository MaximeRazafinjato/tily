using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    private const int CheckedPassphrases = 5;

    public async Task<SyncJoinReviewModel> PrepareJoinAsync(SyncJoinSecretModel secret, CancellationToken token)
    {
        var kind = secret.Method switch
        {
            SyncJoinMethod.Passphrase => SyncEndorsementKind.Passphrase,
            SyncJoinMethod.Recovery => SyncEndorsementKind.Recovery,
            _ => throw new SyncException(SyncMessages.Invalid)
        };
        var recipient = kind == SyncEndorsementKind.Recovery ? SyncKeyringCodec.RecoveryRecipient : SyncKeyringCodec.PassphraseRecipient;
        var recoveryPairs = kind == SyncEndorsementKind.Recovery
            ? SyncSecretPairsModel.FromSeed(SyncSecrets.RecoverySeed(secret.Secret), SyncSecrets.RecoveryPurpose)
            : null;
        var candidates = await ReadTopRegistriesAsync(token) ?? throw new SyncException(SyncEngineMessages.NothingToJoin);
        var listing = await store.ListAsync(token);
        var accepted = new List<(SyncRegistryVerificationModel Verification, SyncDataKeysModel Keys)>();
        string? error = null;
        foreach (var candidate in candidates)
        {
            var keyrings = await KeyringsAsync(listing, SyncRegistryChain.HashOf(candidate.Entries[^1]), token);
            try
            {
                var pairs = recoveryPairs ?? PassphrasePairs(candidate, secret.Secret);
                var opened = new SyncDataKeysModel(OpenUncheckedKeyring(keyrings, recipient, pairs.Exchange.PrivateKey));
                var verification = SyncRegistryChain.VerifyFromEndorsement(candidate, kind, pairs.Signing.PublicKey, pairs.Exchange.PublicKey, opened);
                if (!verification.IsValid)
                {
                    error ??= verification.Error;
                    continue;
                }

                var verifiedKeys = new SyncDataKeysModel(OpenVerifiedKeyring(keyrings, verification, recipient, pairs.Exchange.PrivateKey));
                var complete = SyncRegistryChain.VerifyFromEndorsement(candidate, kind, pairs.Signing.PublicKey, pairs.Exchange.PublicKey, verifiedKeys);
                if (complete.IsValid)
                {
                    accepted.Add((complete, verifiedKeys));
                }
                else
                {
                    error ??= complete.Error;
                }
            }
            catch (SyncException exception)
            {
                error ??= exception.Message;
            }
        }

        if (accepted.Count == 0)
        {
            throw new SyncException(error ?? SyncMessages.RegistryInconsistent);
        }

        var (winner, winnerKeys) = accepted.MinBy(result => result.Verification.HeadHash, StringComparer.Ordinal);
        return new SyncJoinReviewModel(secret.Method, DevicesOf(winner.Head!, winnerKeys, null), RemovalsOf(winner.Chain, winnerKeys), time.GetUtcNow() + PairingLifetime)
        {
            Sequence = winner.Head!.Sequence,
            HeadHash = winner.HeadHash!,
            Keys = winnerKeys
        };
    }

    public async Task CompleteJoinAsync(SyncJoinReviewModel review, string deviceName, CancellationToken token)
    {
        if (time.GetUtcNow() > review.ExpiresAt || review.HeadHash.Length == 0)
        {
            throw new SyncException(SyncEngineMessages.JoinExpired);
        }

        RequireDeviceName(deviceName);
        var device = SyncEngineKeys.NewDevice(SyncKeys.NewId(), review.Keys);
        await CommitAsync(
            stateToken => ReviewedStateAsync(review, device, stateToken),
            state => JoinChange(state!, device, deviceName, review.Method),
            token);
    }

    private async Task<SyncEngineStateModel> ReviewedStateAsync(SyncJoinReviewModel review, SyncDeviceKeysModel device, CancellationToken token)
    {
        var state = await AnchoredStateAsync(review.Sequence, review.HeadHash, device, false, token);
        return state.Head.Sequence == review.Sequence && string.Equals(state.HeadHash, review.HeadHash, StringComparison.Ordinal)
            ? state
            : throw new SyncException(SyncEngineMessages.JoinReviewOutdated);
    }

    public async Task<SyncRotationModel> SetPassphraseAsync(string phrase, string? email, Func<SyncCategory, byte[]?> localExport, CancellationToken token)
    {
        var state = await FreshMemberStateAsync(token);
        var ownName = NamesOf(state).FirstOrDefault(name => name.Id == state.Device.DeviceId)?.Name ?? string.Empty;
        if (SyncPassphrasePolicy.Problem(phrase, ownName, email) is { } problem)
        {
            throw new SyncException(problem);
        }

        RequireNewPassphrase(state, phrase);
        var salt = SyncSecrets.NewSalt();
        var pairs = SyncSecretPairsModel.FromSeed(SyncSecrets.PassphraseSeed(phrase, salt, PassphraseIterations), SyncSecrets.PassphrasePurpose);
        var passphrase = new SyncPassphraseKeysModel
        {
            Salt = SyncBase64.Encode(salt),
            Iterations = PassphraseIterations,
            SigningKey = pairs.Public.SigningKey,
            ExchangeKey = pairs.Public.ExchangeKey
        };
        return await RotateAsync(
            (current, dataKey) => RotationChange(current, dataKey, SyncRegistryKind.Passphrase, current.Head.Devices, NamesOf(current), current.Head.Recovery, passphrase,
                file => SyncRegistryChain.Endorse(file, SyncEndorsementKind.Passphrase, file.Entries.Count - 1, pairs.Signing.PrivateKey)),
            localExport,
            null,
            token);
    }

    public async Task<SyncRotationModel> RenewRecoveryKeyAsync(Func<SyncCategory, byte[]?> localExport, CancellationToken token)
    {
        var recoveryKey = SyncSecrets.NewRecoveryKey();
        var recovery = SyncSecretPairsModel.FromSeed(SyncSecrets.RecoverySeed(recoveryKey), SyncSecrets.RecoveryPurpose);
        return await RotateAsync(
            (current, dataKey) => RotationChange(current, dataKey, SyncRegistryKind.Recovery, current.Head.Devices, NamesOf(current), recovery.Public, current.Head.Passphrase,
                file => SyncRegistryChain.Endorse(file, SyncEndorsementKind.Recovery, file.Entries.Count - 1, recovery.Signing.PrivateKey)),
            localExport,
            recoveryKey,
            token);
    }

    public async Task RenameAsync(string name, CancellationToken token)
    {
        RequireDeviceName(name);
        await CommitAsync(FreshMemberStateAsync, state =>
        {
            var current = state!;
            var me = current.Device.DeviceId;
            var names = NamesOf(current);
            RequireUniqueName(names, name, me);
            var entry = NextEntry(
                current,
                SyncRegistryKind.Rename,
                me,
                current.DataKey,
                current.Head.Devices,
                names.Select(candidate => candidate.Id == me ? candidate with { Name = name } : candidate).ToList(),
                current.Head.Recovery,
                current.Head.Passphrase);
            return new SyncRegistryChangeModel(entry, current.Device.SigningPrivate, null, current.DataKey, file => file, current.Device);
        }, token);
    }

    private SyncRegistryChangeModel JoinChange(SyncEngineStateModel state, SyncDeviceKeysModel device, string deviceName, SyncJoinMethod method)
    {
        var names = NamesOf(state);
        RequireUniqueName(names, deviceName, null);
        var entry = NextEntry(
            state,
            SyncRegistryKind.Join,
            device.DeviceId,
            state.DataKey,
            [.. state.Head.Devices, SyncEngineKeys.RecordOf(device)],
            [.. names, NameOf(device.DeviceId, deviceName, time.GetUtcNow(), method)],
            state.Head.Recovery,
            state.Head.Passphrase);
        return new SyncRegistryChangeModel(entry, device.SigningPrivate, state.DataKey, state.DataKey, file => file, device);
    }

    private static SyncSecretPairsModel PassphrasePairs(SyncRegistryFileModel candidate, string phrase)
    {
        var head = SyncJson.Read<SyncRegistryEntryModel>(SyncBase64.Decode(candidate.Entries[^1].Payload, SyncRegistryChain.MaxPayloadBytes));
        var passphrase = head.Passphrase ?? throw new SyncException(SyncMessages.NoPassphrase);
        var salt = SyncBase64.DecodeExact(passphrase.Salt, SyncSecrets.SaltBytes);
        return SyncSecretPairsModel.FromSeed(SyncSecrets.PassphraseSeed(phrase, salt, passphrase.Iterations), SyncSecrets.PassphrasePurpose);
    }

    private static void RequireNewPassphrase(SyncEngineStateModel state, string phrase)
    {
        var previous = state.Verification.Chain
            .Select(entry => entry.Passphrase)
            .OfType<SyncPassphraseKeysModel>()
            .DistinctBy(passphrase => passphrase.Salt, StringComparer.Ordinal)
            .TakeLast(CheckedPassphrases);
        foreach (var passphrase in previous)
        {
            var seed = SyncSecrets.PassphraseSeed(phrase, SyncBase64.DecodeExact(passphrase.Salt, SyncSecrets.SaltBytes), passphrase.Iterations);
            var signing = SyncKeys.FromSeed(seed, SyncSecrets.PassphrasePurpose, SyncKeyUse.Signing);
            if (string.Equals(SyncBase64.Encode(signing.PublicKey), passphrase.SigningKey, StringComparison.Ordinal))
            {
                throw new SyncException(SyncMessages.ReusedPassphrase);
            }
        }
    }

    private static IReadOnlyList<SyncRemovalModel> RemovalsOf(IReadOnlyList<SyncRegistryEntryModel> chain, SyncDataKeysModel keys)
    {
        var removals = new List<SyncRemovalModel>();
        for (var index = 1; index < chain.Count; index++)
        {
            var previous = chain[index - 1];
            var removed = previous.Devices.Where(device => !SyncRegistryRules.Contains(chain[index].Devices, device.Id));
            var names = DevicesOf(previous, keys, null);
            removals.AddRange(removed.Select(device => new SyncRemovalModel(
                names.FirstOrDefault(name => name.Id == device.Id)?.Name ?? string.Empty,
                chain[index].At)));
        }

        return removals;
    }
}
