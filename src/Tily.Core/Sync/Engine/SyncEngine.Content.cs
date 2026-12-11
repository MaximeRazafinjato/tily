using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    public const long MaxVersionJump = 1L << 20;

    public async Task<SyncRemoteVersionsModel> VersionsAsync(CancellationToken token)
    {
        var state = await MemberStateAsync(token);
        var listing = await store.ListAsync(token);
        var versions = new Dictionary<SyncCategory, SyncRemoteVersionModel>();
        foreach (var category in SyncCategories.All)
        {
            if (Best(await ReadBlobsAsync(state, listing, category, token)) is { } best)
            {
                versions[category] = new SyncRemoteVersionModel(best.Header!.Version, best.Header.Emitter, best.Hash);
            }
        }

        return new SyncRemoteVersionsModel(versions);
    }

    public async Task<SyncUploadModel> UploadAsync(SyncCategory category, byte[] payload, long version, CancellationToken token)
    {
        var state = await MemberStateAsync(token);
        var sealedBlob = await SealAsync(state, category, payload, version, token);
        IReadOnlyList<SyncBlobModel> rivals;
        try
        {
            var others = (await store.ListAsync(token)).Where(file => file.Id != sealedBlob.File.Id).ToList();
            rivals = await ReadBlobsAsync(state, others, category, token);
        }
        catch (Exception)
        {
            await store.DeleteAsync(sealedBlob.File.Id, token);
            throw;
        }

        var conflict = rivals.Any(rival => rival.IsValid
            && rival.Header!.Version >= version
            && !string.Equals(rival.Header.Emitter, state.Device.DeviceId, StringComparison.Ordinal));
        IEnumerable<SyncRemoteFileModel> obsolete = conflict ? [sealedBlob.File] : rivals.Select(rival => rival.File);
        foreach (var file in obsolete)
        {
            await store.DeleteAsync(file.Id, token);
        }

        return new SyncUploadModel(category, version, sealedBlob.Blob, conflict);
    }

    public async Task<SyncReceivedModel?> DownloadAsync(SyncCategory category, SyncAcceptedModel? accepted, long minimum, CancellationToken token)
    {
        var state = await MemberStateAsync(token);
        if (await BestBlobAsync(state, category, token) is not { } best)
        {
            return null;
        }

        var version = best.Header!.Version;
        var floor = Math.Max(accepted?.Version ?? 0, minimum);
        if (version < floor)
        {
            throw new SyncException(SyncMessages.Rollback);
        }

        if (accepted is not null && version == accepted.Version)
        {
            return string.Equals(best.Hash, accepted.Blob, StringComparison.Ordinal)
                ? null
                : throw new SyncException(SyncMessages.ConcurrentVersion);
        }

        if (version - floor > MaxVersionJump)
        {
            throw new SyncException(SyncMessages.VersionJump);
        }

        return Opened(state, category, best);
    }

    public async Task<SyncReceivedModel?> DownloadAcceptedAsync(SyncCategory category, SyncAcceptedModel accepted, long minimum, CancellationToken token)
    {
        var state = await MemberStateAsync(token);
        if (await BestBlobAsync(state, category, token) is not { } best)
        {
            return null;
        }

        var version = best.Header!.Version;
        if (version < Math.Max(accepted.Version, minimum))
        {
            throw new SyncException(SyncMessages.Rollback);
        }

        if (version != accepted.Version)
        {
            return null;
        }

        return string.Equals(best.Hash, accepted.Blob, StringComparison.Ordinal)
            ? Opened(state, category, best)
            : throw new SyncException(SyncMessages.ConcurrentVersion);
    }

    public async Task<IReadOnlyList<SyncUploadModel>> RepublishAsync(
        Func<SyncCategory, byte[]?> localExport,
        IReadOnlyDictionary<SyncCategory, long> accepted,
        CancellationToken token)
    {
        _state = null;
        var local = registry.Load() ?? throw new SyncException(SyncEngineMessages.NotPaired);
        var device = keys.Load() ?? throw new SyncRemoteStateException(SyncRemoteStatus.KeysLost, SyncMessages.KeysLost);
        if (SyncDriveNames.Registries(await store.ListAsync(token)).Count > 0)
        {
            throw new SyncException(SyncEngineMessages.RemotePresent);
        }

        var file = new SyncRegistryFileModel { Format = SyncJson.CurrentFormat, Entries = local.Entries, Endorsements = local.Endorsements };
        var verification = SyncRegistryChain.VerifyFromTrusted(file, local, SyncEngineKeys.Of(device), device.DeviceId);
        if (!verification.IsValid || verification.ThisDeviceRemoved)
        {
            throw new SyncException(verification.Error ?? SyncMessages.DeviceRemoved);
        }

        var state = new SyncEngineStateModel(file, verification, device);
        var keyring = KeyringOf(state.Head, state.HeadHash, state.DataKey, device, device.DeviceId, device.SigningPrivate);
        await CreateJsonAsync(SyncDriveNames.Keyring(state.HeadHash), keyring, token);
        await CreateJsonAsync(SyncDriveNames.Registry(state.Head.Sequence), file, token);
        var uploads = new List<SyncUploadModel>();
        var kept = new HashSet<string>(StringComparer.Ordinal);
        foreach (var category in SyncCategories.All)
        {
            if (localExport(category) is { } export)
            {
                var version = Math.Min(accepted.GetValueOrDefault(category) + 1, SyncBlobCodec.MaxVersion);
                var sealedBlob = await SealAsync(state, category, export, version, token);
                kept.Add(sealedBlob.File.Id);
                uploads.Add(new SyncUploadModel(category, version, sealedBlob.Blob, false));
            }
        }

        _state = state;
        await DeleteUnreferencedAsync(state, kept, token);
        return uploads;
    }

    private async Task<(SyncRemoteFileModel File, long Version, string Blob)> SealAsync(SyncEngineStateModel state, SyncCategory category, byte[] payload, long version, CancellationToken token)
    {
        var header = new SyncBlobHeaderModel(category, version, state.Device.DeviceId, state.Head.DataKeyId);
        var blob = SyncBlobCodec.Seal(header, payload, state.DataKey, state.Device.SigningPrivate);
        var file = await store.CreateAsync(SyncContentKeys.FileNameOf(state.DataKey, category), blob, token);
        return (file, version, SyncHex.Hash(blob));
    }

    private async Task<IReadOnlyList<SyncBlobModel>> ReadBlobsAsync(SyncEngineStateModel state, IReadOnlyList<SyncRemoteFileModel> listing, SyncCategory category, CancellationToken token)
    {
        var name = SyncContentKeys.FileNameOf(state.DataKey, category);
        var knownKeyIds = state.Verification.Chain.Select(entry => entry.DataKeyId)
            .Concat(state.Device.DataKeys.Select(key => key.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var blobs = new List<SyncBlobModel>();
        foreach (var file in listing.Where(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal)))
        {
            byte[]? content;
            try
            {
                content = await store.ReadAsync(file, SyncCategories.MaxPayloadBytes(category) + BlobMargin, token);
            }
            catch (SyncException exception) when (IsRefusal(exception))
            {
                blobs.Add(new SyncBlobModel(file, [], null, string.Empty, exception.Message, false));
                continue;
            }

            if (content is not null)
            {
                blobs.Add(Checked(state.Head, file, content, category, knownKeyIds));
            }
        }

        return blobs;
    }

    private static SyncBlobModel Checked(SyncRegistryEntryModel head, SyncRemoteFileModel file, byte[] content, SyncCategory category, IReadOnlySet<string> knownKeyIds)
    {
        var hash = SyncHex.Hash(content);
        SyncBlobHeaderModel header;
        try
        {
            header = SyncBlobCodec.ReadHeader(content);
        }
        catch (SyncException exception)
        {
            return new SyncBlobModel(file, content, null, hash, exception.Message, false);
        }

        if (header.Category != category)
        {
            return new SyncBlobModel(file, content, null, hash, SyncMessages.Invalid, false);
        }

        var emitter = head.Devices.FirstOrDefault(device => string.Equals(device.Id, header.Emitter, StringComparison.Ordinal));
        if (emitter is null)
        {
            return new SyncBlobModel(file, content, null, hash, SyncMessages.UnknownDevice, false);
        }

        if (!SyncBlobCodec.VerifySignature(content, SyncPublicKeys.Import(emitter.SigningKey, SyncKeyUse.Signing)))
        {
            return new SyncBlobModel(file, content, null, hash, SyncMessages.BadSignature, false);
        }

        if (!string.Equals(header.DataKeyId, head.DataKeyId, StringComparison.Ordinal))
        {
            var stale = knownKeyIds.Contains(header.DataKeyId);
            return new SyncBlobModel(file, content, null, hash, stale ? SyncMessages.StaleKey : SyncMessages.Undecryptable, stale);
        }

        return new SyncBlobModel(file, content, header, hash, null, false);
    }

    private async Task<SyncBlobModel?> BestBlobAsync(SyncEngineStateModel state, SyncCategory category, CancellationToken token)
    {
        var blobs = await ReadBlobsAsync(state, await store.ListAsync(token), category, token);
        if (blobs.Count == 0)
        {
            return null;
        }

        return Best(blobs) ?? throw (blobs.Any(blob => blob.StaleKey) ? new SyncStaleKeyException() : new SyncException(blobs[0].Error!));
    }

    private static SyncReceivedModel Opened(SyncEngineStateModel state, SyncCategory category, SyncBlobModel best) =>
        new(category, best.Header!.Version, best.Header.Emitter, best.Hash, SyncBlobCodec.Open(best.Content, state.DataKey, SyncCategories.MaxPayloadBytes(category)));

    private static SyncBlobModel? Best(IEnumerable<SyncBlobModel> blobs) =>
        blobs.Where(blob => blob.IsValid)
            .OrderByDescending(blob => blob.Header!.Version)
            .ThenBy(blob => blob.Hash, StringComparer.Ordinal)
            .FirstOrDefault();
}
