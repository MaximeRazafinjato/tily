using Tily.Core.Sync.Content;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    public async Task<SyncRemoteVersionsModel?> DepartureVersionsAsync(CancellationToken token)
    {
        if (DepartureOf(await MemberStateAsync(token)) is not { } before)
        {
            return null;
        }

        var contents = await ReadContentsAsync(before, token);
        if (contents.All(content => content.Blobs.Count == 0))
        {
            return null;
        }

        var versions = new Dictionary<SyncCategory, SyncRemoteVersionModel>();
        foreach (var (category, blobs) in contents)
        {
            if (Best(blobs) is { } best)
            {
                versions[category] = new SyncRemoteVersionModel(best.Header!.Version, best.Header.Emitter, best.Hash);
            }
        }

        return new SyncRemoteVersionsModel(versions);
    }

    public async Task<SyncRotationModel> AdoptDepartureAsync(Func<SyncCategory, byte[]?> localExport, CancellationToken token)
    {
        var after = await MemberStateAsync(token);
        if (DepartureOf(after) is not { } before)
        {
            return SyncRotationModel.Empty(null);
        }

        var contents = await ReadContentsAsync(before, token);
        var listing = await store.ListAsync(token);
        var rotated = new List<SyncRotatedCategoryModel>();
        var deleted = new List<SyncCategory>();
        var obsolete = new List<string>();
        foreach (var (category, blobs) in contents.Where(content => content.Blobs.Count > 0))
        {
            if ((await ReadBlobsAsync(after, listing, category, token)).Any(blob => blob.IsValid))
            {
                obsolete.AddRange(blobs.Select(blob => blob.File.Id));
                continue;
            }

            var migrated = await MigrateAsync(before, after, category, blobs, localExport, token);
            if (migrated is { } kept && await OutrunAsync(after, kept.FileId, kept.Category, token))
            {
                continue;
            }

            if (migrated is null)
            {
                deleted.Add(category);
            }
            else
            {
                rotated.Add(migrated.Value.Category);
            }

            obsolete.AddRange(blobs.Select(blob => blob.File.Id));
        }

        foreach (var id in obsolete)
        {
            await store.DeleteAsync(id, token);
        }

        return new SyncRotationModel(null, rotated, deleted, deleted.Select(SyncEngineMessages.CategoryDeleted).ToList());
    }

    private async Task<bool> OutrunAsync(SyncEngineStateModel state, string fileId, SyncRotatedCategoryModel migrated, CancellationToken token)
    {
        var others = (await store.ListAsync(token)).Where(file => file.Id != fileId).ToList();
        var rivals = await ReadBlobsAsync(state, others, migrated.Category, token);
        if (!rivals.Any(rival => rival.IsValid
            && rival.Header!.Version >= migrated.Version
            && !string.Equals(rival.Header.Emitter, state.Device.DeviceId, StringComparison.Ordinal)))
        {
            return false;
        }

        await store.DeleteAsync(fileId, token);
        return true;
    }

    private static SyncEngineStateModel? DepartureOf(SyncEngineStateModel state)
    {
        var chain = state.Verification.Chain;
        for (var index = chain.Count - 1; index >= 1 && string.Equals(chain[index].DataKeyId, state.Head.DataKeyId, StringComparison.Ordinal); index--)
        {
            var entry = chain[index];
            if (!SyncEnums.TryParse<SyncRegistryKind>(entry.Kind, out var kind) || kind != SyncRegistryKind.Remove || SyncRegistryRules.Contains(entry.Devices, entry.Signer))
            {
                continue;
            }

            var previous = chain[index - 1];
            return state.Device.DataKey(previous.DataKeyId) is null
                ? null
                : state with { Verification = state.Verification with { Head = previous, HeadHash = SyncRegistryChain.HashOf(state.File.Entries[index - 1]) } };
        }

        return null;
    }
}
