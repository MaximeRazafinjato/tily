using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine
{
    private SyncRegistryUpdateModel Report(SyncEngineStateModel state)
    {
        var local = registry.Load();
        var reported = local?.ReportedHash ?? state.HeadHash;
        var update = UpdateOf(state, IndexOfHash(state.File.Entries, state.Verification.Chain.Count, reported));
        if (local is not null && !string.Equals(local.ReportedHash ?? local.HeadHash, local.HeadHash, StringComparison.Ordinal))
        {
            registry.Save(local with { ReportedHash = local.HeadHash });
        }

        return update;
    }

    private void SaveRegistry(SyncRegistryFileModel file, string headHash, SyncLocalRegistryModel? previous)
    {
        var reported = previous is null ? headHash : UnreportedAnchor(previous, file);
        registry.Save(new SyncLocalRegistryModel(file.Entries, file.Endorsements, headHash, reported));
    }

    private static string UnreportedAnchor(SyncLocalRegistryModel previous, SyncRegistryFileModel file)
    {
        var index = IndexOfHash(previous.Entries, previous.Entries.Count, previous.ReportedHash ?? previous.HeadHash);
        while (index > 0 && (index >= file.Entries.Count || !string.Equals(file.Entries[index].Payload, previous.Entries[index].Payload, StringComparison.Ordinal)))
        {
            index--;
        }

        return SyncRegistryChain.HashOf(file.Entries[index]);
    }

    private static int IndexOfHash(IReadOnlyList<SyncRegistryRecordModel> entries, int count, string hash)
    {
        for (var index = count - 1; index >= 0; index--)
        {
            if (string.Equals(SyncRegistryChain.HashOf(entries[index]), hash, StringComparison.Ordinal))
            {
                return index;
            }
        }

        return count - 1;
    }

    private static SyncRegistryUpdateModel UpdateOf(SyncEngineStateModel state, int reported)
    {
        var chain = state.Verification.Chain;
        var anchor = chain[reported];
        var head = state.Head;
        var me = state.Device.DeviceId;
        var addedByOthers = chain
            .Select((entry, index) => (Entry: entry, Index: index))
            .Where(item => item.Index > reported && !string.Equals(item.Entry.Signer, me, StringComparison.Ordinal))
            .SelectMany(item => item.Entry.Devices.Where(device => !SyncRegistryRules.Contains(chain[item.Index - 1].Devices, device.Id)))
            .Select(device => device.Id)
            .ToHashSet(StringComparer.Ordinal);
        var devices = DevicesOf(head, state.Keys, me);
        return new SyncRegistryUpdateModel(
            SyncRegistryChain.HashOf(state.File.Entries[0]),
            head.Sequence,
            devices,
            devices.Where(device => !device.Current && addedByOthers.Contains(device.Id)).ToList(),
            anchor.Devices.Where(device => !SyncRegistryRules.Contains(head.Devices, device.Id)).Select(device => device.Id).ToList(),
            !string.Equals(anchor.DataKeyId, head.DataKeyId, StringComparison.Ordinal),
            state.Removed,
            head.Passphrase is not null);
    }

    private static IReadOnlyList<SyncDeviceInfoModel> DevicesOf(SyncRegistryEntryModel head, SyncDataKeysModel keys, string? current)
    {
        IReadOnlyList<SyncDeviceNameModel>? names;
        try
        {
            names = SyncRegistryRules.Names(head, keys);
        }
        catch (SyncException)
        {
            names = null;
        }

        return head.Devices.Select(device =>
        {
            var name = names?.FirstOrDefault(candidate => candidate.Id == device.Id);
            var fingerprint = SyncFingerprint.Of(
                SyncPublicKeys.Import(device.SigningKey, SyncKeyUse.Signing),
                SyncPublicKeys.Import(device.ExchangeKey, SyncKeyUse.Exchange));
            return new SyncDeviceInfoModel(
                device.Id,
                name?.Name ?? string.Empty,
                fingerprint,
                name?.AddedAt ?? head.At,
                SyncEnums.TryParse<SyncJoinMethod>(name?.Method, out var method) ? method : null,
                string.Equals(device.Id, current, StringComparison.Ordinal));
        }).ToList();
    }
}
