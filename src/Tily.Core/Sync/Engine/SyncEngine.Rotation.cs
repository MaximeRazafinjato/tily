using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    public async Task<SyncRotationModel> RemoveDeviceAsync(string deviceId, Func<SyncCategory, byte[]?> localExport, CancellationToken token)
    {
        var state = await FreshMemberStateAsync(token);
        if (!SyncRegistryRules.Contains(state.Head.Devices, deviceId))
        {
            throw new SyncException(SyncEngineMessages.UnknownDevice);
        }

        if (string.Equals(deviceId, state.Device.DeviceId, StringComparison.Ordinal))
        {
            await CommitAsync(
                FreshMemberStateAsync,
                current => RotationChange(current!, SyncKeys.NewDataKey(), SyncRegistryKind.Remove, Without(current!.Head.Devices, deviceId), WithoutName(NamesOf(current), deviceId), current.Head.Recovery, current.Head.Passphrase, file => file),
                token);
            await ForgetAsync(token);
            return SyncRotationModel.Empty(null);
        }

        var recoveryKey = SyncSecrets.NewRecoveryKey();
        var recovery = SyncSecretPairsModel.FromSeed(SyncSecrets.RecoverySeed(recoveryKey), SyncSecrets.RecoveryPurpose);
        return await RotateAsync(
            (current, dataKey) => RotationChange(current, dataKey, SyncRegistryKind.Remove, Without(current.Head.Devices, deviceId), WithoutName(NamesOf(current), deviceId), recovery.Public, null,
                file => SyncRegistryChain.WithoutEndorsement(
                    SyncRegistryChain.Endorse(file, SyncEndorsementKind.Recovery, file.Entries.Count - 1, recovery.Signing.PrivateKey),
                    SyncEndorsementKind.Passphrase)),
            localExport,
            recoveryKey,
            token);
    }

    private async Task<SyncRotationModel> RotateAsync(
        Func<SyncEngineStateModel, byte[], SyncRegistryChangeModel> build,
        Func<SyncCategory, byte[]?> localExport,
        string? recoveryKey,
        CancellationToken token)
    {
        var read = await FreshMemberStateAsync(token);
        var contents = await ReadContentsAsync(read, token);
        var commit = await CommitAsync(FreshMemberStateAsync, state => build(state!, SyncKeys.NewDataKey()), token);
        var before = commit.Base!;
        var after = commit.State;
        if (!string.Equals(before.Head.DataKeyId, read.Head.DataKeyId, StringComparison.Ordinal))
        {
            contents = await ReadContentsAsync(before, token);
        }

        var rotated = new List<SyncRotatedCategoryModel>();
        var deleted = new List<SyncCategory>();
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var (category, blobs) in contents)
        {
            if (blobs.Count == 0)
            {
                continue;
            }

            var migrated = await MigrateAsync(before, after, category, blobs, localExport, token);
            if (migrated is null)
            {
                deleted.Add(category);
                continue;
            }

            kept.Add(migrated.Value.FileId);
            rotated.Add(migrated.Value.Category);
        }

        await DeleteUnreferencedAsync(after, kept, token);
        return new SyncRotationModel(recoveryKey, rotated, deleted, deleted.Select(SyncEngineMessages.CategoryDeleted).ToList());
    }

    private async Task<IReadOnlyList<(SyncCategory Category, IReadOnlyList<SyncBlobModel> Blobs)>> ReadContentsAsync(SyncEngineStateModel state, CancellationToken token)
    {
        var listing = await store.ListAsync(token);
        var contents = new List<(SyncCategory Category, IReadOnlyList<SyncBlobModel> Blobs)>();
        foreach (var category in SyncCategories.All)
        {
            contents.Add((category, await ReadBlobsAsync(state, listing, category, token)));
        }

        return contents;
    }

    private async Task<(string FileId, SyncRotatedCategoryModel Category)?> MigrateAsync(
        SyncEngineStateModel before,
        SyncEngineStateModel after,
        SyncCategory category,
        IReadOnlyList<SyncBlobModel> blobs,
        Func<SyncCategory, byte[]?> localExport,
        CancellationToken token)
    {
        var best = Best(blobs);
        var nextVersion = Math.Min(blobs.Select(blob => blob.Header?.Version ?? 0).Max() + 1, SyncBlobCodec.MaxVersion);
        if (best is not null && SyncRegistryRules.Contains(after.Head.Devices, best.Header!.Emitter) && Opened(best, before, category) is { } payload)
        {
            var resealed = await SealAsync(after, category, payload, Math.Min(best.Header.Version + 1, SyncBlobCodec.MaxVersion), token);
            return (resealed.File.Id, new SyncRotatedCategoryModel(category, resealed.Version, resealed.Blob, best.Hash, false));
        }

        if (localExport(category) is not { } export)
        {
            return null;
        }

        var exported = await SealAsync(after, category, export, nextVersion, token);
        return (exported.File.Id, new SyncRotatedCategoryModel(category, exported.Version, exported.Blob, best?.Hash, true));
    }

    private static byte[]? Opened(SyncBlobModel blob, SyncEngineStateModel state, SyncCategory category)
    {
        try
        {
            return SyncBlobCodec.Open(blob.Content, state.DataKey, SyncCategories.MaxPayloadBytes(category));
        }
        catch (SyncException)
        {
            return null;
        }
    }

    private SyncRegistryChangeModel RotationChange(
        SyncEngineStateModel state,
        byte[] dataKey,
        SyncRegistryKind kind,
        IReadOnlyList<SyncRegistryDeviceModel> devices,
        IReadOnlyList<SyncDeviceNameModel> names,
        SyncSecretKeysModel recovery,
        SyncPassphraseKeysModel? passphrase,
        Func<SyncRegistryFileModel, SyncRegistryFileModel> endorsements)
    {
        var entry = NextEntry(state, kind, state.Device.DeviceId, dataKey, devices, names, recovery, passphrase);
        var device = SyncEngineKeys.With(state.Device, [new SyncDataKeyModel(entry.DataKeyId, dataKey)], entry.DataKeyId);
        return new SyncRegistryChangeModel(entry, state.Device.SigningPrivate, null, dataKey, endorsements, device);
    }

    private async Task DeleteUnreferencedAsync(SyncEngineStateModel state, IReadOnlySet<string> keptIds, CancellationToken token)
    {
        var keptNames = new HashSet<string>(StringComparer.Ordinal)
        {
            SyncDriveNames.Registry(state.Head.Sequence),
            SyncDriveNames.Keyring(state.HeadHash)
        };
        var listing = await store.ListAsync(token);
        foreach (var file in listing.Where(file => !keptIds.Contains(file.Id) && !keptNames.Contains(file.Name)).ToList())
        {
            await store.DeleteAsync(file.Id, token);
        }
    }

    private static IReadOnlyList<SyncRegistryDeviceModel> Without(IReadOnlyList<SyncRegistryDeviceModel> devices, string deviceId) =>
        devices.Where(device => !string.Equals(device.Id, deviceId, StringComparison.Ordinal)).ToList();

    private static IReadOnlyList<SyncDeviceNameModel> WithoutName(IReadOnlyList<SyncDeviceNameModel> names, string deviceId) =>
        names.Where(name => !string.Equals(name.Id, deviceId, StringComparison.Ordinal)).ToList();
}
