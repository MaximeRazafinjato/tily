using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Registry;

internal static class SyncRegistryRules
{
    public static SyncRegistryKind Structure(SyncRegistryEntryModel entry, int sequence)
    {
        if (!SyncEnums.TryParse<SyncRegistryKind>(entry.Kind, out var kind) || entry.Sequence != sequence)
        {
            throw Inconsistent();
        }

        var minDevices = kind == SyncRegistryKind.Remove ? 0 : 1;
        var wellFormed = (sequence == 0 ? entry.Previous.Length == 0 && kind == SyncRegistryKind.Genesis : SyncHex.IsHash(entry.Previous) && kind != SyncRegistryKind.Genesis)
            && SyncHex.IsId(entry.Signer)
            && SyncHex.IsId(entry.DataKeyId)
            && entry.Names.Length > 0
            && entry.Devices.Count >= minDevices
            && entry.Devices.Count <= SyncRegistryChain.MaxDevices
            && entry.Devices.All(device => device is not null && SyncHex.IsId(device.Id))
            && entry.Devices.Select(device => device.Id).Distinct(StringComparer.Ordinal).Count() == entry.Devices.Count;
        if (!wellFormed)
        {
            throw Inconsistent();
        }

        foreach (var device in entry.Devices)
        {
            SyncPublicKeys.Import(device.SigningKey, SyncKeyUse.Signing);
            SyncPublicKeys.Import(device.ExchangeKey, SyncKeyUse.Exchange);
        }

        SyncPublicKeys.Import(entry.Recovery.SigningKey, SyncKeyUse.Signing);
        SyncPublicKeys.Import(entry.Recovery.ExchangeKey, SyncKeyUse.Exchange);
        if (entry.Passphrase is { } passphrase)
        {
            SyncBase64.DecodeExact(passphrase.Salt, SyncSecrets.SaltBytes);
            if (passphrase.Iterations is < SyncSecrets.MinPassphraseIterations or > SyncSecrets.MaxPassphraseIterations)
            {
                throw Inconsistent();
            }

            SyncPublicKeys.Import(passphrase.SigningKey, SyncKeyUse.Signing);
            SyncPublicKeys.Import(passphrase.ExchangeKey, SyncKeyUse.Exchange);
        }

        var signerPresent = Contains(entry.Devices, entry.Signer);
        if (kind == SyncRegistryKind.Genesis ? entry.Devices.Count != 1 || !signerPresent : kind != SyncRegistryKind.Remove && !signerPresent)
        {
            throw Inconsistent();
        }

        return kind;
    }

    public static void Transition(SyncRegistryEntryModel previous, SyncRegistryEntryModel entry, SyncRegistryKind kind, IReadOnlySet<string> usedDataKeyIds)
    {
        var signerWasMember = Contains(previous.Devices, entry.Signer);
        var sameDevices = entry.Devices.Count == previous.Devices.Count && previous.Devices.All(device => Kept(entry.Devices, device));
        var sameKey = entry.DataKeyId == previous.DataKeyId;
        var newKey = !usedDataKeyIds.Contains(entry.DataKeyId);
        var sameRecovery = entry.Recovery == previous.Recovery;
        var samePassphrase = entry.Passphrase == previous.Passphrase;
        var oneAdded = entry.Devices.Count == previous.Devices.Count + 1 && previous.Devices.All(device => Kept(entry.Devices, device));
        var oneRemoved = entry.Devices.Count + 1 == previous.Devices.Count && entry.Devices.All(device => Kept(previous.Devices, device));

        var allowed = kind switch
        {
            SyncRegistryKind.Pair => signerWasMember && oneAdded && sameKey && sameRecovery && samePassphrase,
            SyncRegistryKind.Join => !signerWasMember && oneAdded && sameKey && sameRecovery && samePassphrase,
            SyncRegistryKind.Remove => signerWasMember && oneRemoved && newKey && (samePassphrase || entry.Passphrase is null),
            SyncRegistryKind.Passphrase => signerWasMember && sameDevices && newKey && sameRecovery && entry.Passphrase is not null && !samePassphrase,
            SyncRegistryKind.Recovery => signerWasMember && sameDevices && newKey && !sameRecovery && samePassphrase,
            SyncRegistryKind.Rename => signerWasMember && sameDevices && sameKey && sameRecovery && samePassphrase,
            _ => false
        };

        if (!allowed)
        {
            throw Inconsistent();
        }
    }

    public static IReadOnlyList<SyncDeviceNameModel>? Names(SyncRegistryEntryModel entry, SyncDataKeysModel keys)
    {
        var names = SyncRegistryNames.Open(keys.Find(entry.DataKeyId), entry.Sequence, entry.Names);
        if (names is null)
        {
            return null;
        }

        var valid = names.Count == entry.Devices.Count
            && names.All(name => name is not null && SyncDeviceNames.IsValid(name.Name) && MethodIsValid(name.Method))
            && entry.Devices.All(device => names.Count(name => name.Id == device.Id) == 1)
            && SyncDeviceNames.AreDistinct(names.Select(name => name.Name));
        return valid ? names : throw new SyncException(SyncMessages.RegistryInconsistent);
    }

    public static void NameTransition(IReadOnlyList<SyncDeviceNameModel> previous, IReadOnlyList<SyncDeviceNameModel> current, SyncRegistryEntryModel entry, SyncRegistryKind kind)
    {
        foreach (var name in current)
        {
            var before = previous.FirstOrDefault(candidate => candidate.Id == name.Id);
            var allowed = before is null
                ? NewDeviceMethodIsValid(name.Method, kind)
                : name == before || (kind == SyncRegistryKind.Rename && name.Id == entry.Signer && name with { Name = before.Name } == before);
            if (!allowed)
            {
                throw Inconsistent();
            }
        }
    }

    public static bool Contains(IReadOnlyList<SyncRegistryDeviceModel> devices, string? id) =>
        devices.Any(device => string.Equals(device.Id, id, StringComparison.Ordinal));

    private static bool Kept(IReadOnlyList<SyncRegistryDeviceModel> devices, SyncRegistryDeviceModel device) =>
        devices.Any(candidate => candidate == device);

    private static bool MethodIsValid(string? method) => method is null || SyncEnums.TryParse<SyncJoinMethod>(method, out _);

    private static bool NewDeviceMethodIsValid(string? method, SyncRegistryKind kind) =>
        SyncEnums.TryParse<SyncJoinMethod>(method, out var parsed) && kind switch
        {
            SyncRegistryKind.Pair => parsed == SyncJoinMethod.Code,
            SyncRegistryKind.Join => parsed is SyncJoinMethod.Passphrase or SyncJoinMethod.Recovery,
            _ => false
        };

    private static SyncException Inconsistent() => new(SyncMessages.RegistryInconsistent);
}
