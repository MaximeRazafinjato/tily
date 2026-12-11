using System.Security.Cryptography;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Registry;

public static class SyncRegistryChain
{
    public const int MaxEntries = 256;
    public const int MaxDevices = 32;
    public const int MaxEndorsements = 8;
    public const int MaxPayloadBytes = 64 * 1024;
    public const int ProofBytes = 32;

    public static SyncRegistryVerificationModel VerifyFromTrusted(SyncRegistryFileModel remote, SyncLocalRegistryModel local, SyncDataKeysModel keys, string? deviceId = null) => Guard(() =>
    {
        RequireShape(remote);
        var anchor = local.Entries.Count - 1;
        if (anchor < 0)
        {
            throw new SyncException(SyncMessages.RegistryInconsistent);
        }

        if (remote.Entries.Count - 1 < anchor)
        {
            return SyncRegistryVerificationModel.Failure(SyncMessages.RegistryRollback, true);
        }

        var samePrefix = Enumerable.Range(0, anchor + 1).All(index => string.Equals(remote.Entries[index].Payload, local.Entries[index].Payload, StringComparison.Ordinal));
        if (!samePrefix || !string.Equals(HashOf(remote.Entries[anchor]), local.HeadHash, StringComparison.Ordinal))
        {
            return SyncRegistryVerificationModel.Failure(SyncMessages.RegistryDiverged, true);
        }

        return Forward(remote, Prefix(remote, anchor), keys, deviceId);
    });

    public static SyncRegistryVerificationModel VerifyFromAnchor(SyncRegistryFileModel remote, int sequence, string payloadHash, SyncDataKeysModel? keys = null, string? deviceId = null) => Guard(() =>
    {
        RequireShape(remote);
        if (sequence >= remote.Entries.Count)
        {
            return SyncRegistryVerificationModel.Failure(SyncMessages.RegistryRollback, true);
        }

        if (sequence < 0 || !string.Equals(HashOf(remote.Entries[sequence]), payloadHash, StringComparison.Ordinal))
        {
            throw new SyncException(SyncMessages.RegistryInconsistent);
        }

        return Forward(remote, Prefix(remote, sequence), keys ?? SyncDataKeysModel.Empty, deviceId);
    });

    public static SyncRegistryVerificationModel VerifyFromEndorsement(SyncRegistryFileModel remote, SyncEndorsementKind kind, byte[] signingPublic, byte[] exchangePublic, SyncDataKeysModel? keys = null, string? deviceId = null) => Guard(() =>
    {
        RequireShape(remote);
        var anchor = EndorsedSequence(remote, kind, signingPublic, exchangePublic);
        if (anchor is not { } sequence)
        {
            return SyncRegistryVerificationModel.Failure(UnendorsedMessage(remote, kind, signingPublic, exchangePublic));
        }

        var result = Forward(remote, Prefix(remote, sequence), keys ?? SyncDataKeysModel.Empty, deviceId);
        if (result.Head is { } head && !Carries(head, kind, signingPublic, exchangePublic))
        {
            return SyncRegistryVerificationModel.Failure(StaleMessage(kind));
        }

        return result;
    });

    public static SyncRegistryFileModel Append(SyncRegistryFileModel file, SyncRegistryEntryModel entry, byte[] signingPrivate, byte[]? previousDataKey)
    {
        if (file.Entries.Count >= MaxEntries)
        {
            throw new SyncException(SyncMessages.ChainFull);
        }

        var previous = file.Entries.Count == 0 ? string.Empty : HashOf(file.Entries[^1]);
        if (entry.Sequence != file.Entries.Count || !string.Equals(entry.Previous, previous, StringComparison.Ordinal))
        {
            throw new SyncException(SyncMessages.RegistryInconsistent);
        }

        var payload = SyncJson.Write(entry);
        var record = new SyncRegistryRecordModel
        {
            Payload = SyncBase64.Encode(payload),
            Signature = SyncBase64.Encode(SyncSignature.Sign(signingPrivate, SyncSigned.Registre, payload)),
            Proof = previousDataKey is null ? null : SyncBase64.Encode(ProofOf(previousDataKey, payload))
        };
        return file with { Entries = [.. file.Entries, record] };
    }

    public static SyncRegistryFileModel Endorse(SyncRegistryFileModel file, SyncEndorsementKind kind, int sequence, byte[] derivedSigningPrivate)
    {
        if (sequence < 0 || sequence >= file.Entries.Count)
        {
            throw new SyncException(SyncMessages.RegistryInconsistent);
        }

        var digest = SHA256.HashData(PayloadOf(file.Entries[sequence]));
        var endorsement = new SyncEndorsementModel
        {
            Kind = SyncEnums.Name(kind),
            Sequence = sequence,
            Signature = SyncBase64.Encode(SyncSignature.Sign(derivedSigningPrivate, SyncSigned.Aval, digest))
        };
        var remaining = WithoutEndorsement(file, kind);
        return remaining with { Endorsements = [.. remaining.Endorsements, endorsement] };
    }

    public static SyncRegistryFileModel WithoutEndorsement(SyncRegistryFileModel file, SyncEndorsementKind kind)
    {
        var name = SyncEnums.Name(kind);
        return file with { Endorsements = file.Endorsements.Where(endorsement => !string.Equals(endorsement.Kind, name, StringComparison.Ordinal)).ToList() };
    }

    public static string HashOf(SyncRegistryRecordModel record) => SyncHex.Hash(PayloadOf(record));

    public static SyncRegistryVerificationModel? Winner(IEnumerable<SyncRegistryVerificationModel> candidates) =>
        candidates.Where(candidate => candidate.IsValid).MinBy(candidate => candidate.HeadHash, StringComparer.Ordinal);

    private static SyncRegistryVerificationModel Forward(SyncRegistryFileModel remote, List<SyncRegistryEntryModel> chain, SyncDataKeysModel keys, string? deviceId)
    {
        var anchor = chain[^1];
        var usedDataKeyIds = chain.Select(entry => entry.DataKeyId).ToHashSet(StringComparer.Ordinal);
        for (var sequence = chain.Count; sequence < remote.Entries.Count; sequence++)
        {
            var previous = chain[^1];
            if (remote.Entries[sequence].Proof is not null && keys.Find(previous.DataKeyId) is null)
            {
                return SyncRegistryVerificationModel.MissingKey(previous.DataKeyId);
            }

            var entry = Verified(remote.Entries[sequence], previous, keys);
            var kind = SyncRegistryRules.Structure(entry, sequence);
            if (!string.Equals(entry.Previous, HashOf(remote.Entries[sequence - 1]), StringComparison.Ordinal))
            {
                throw new SyncException(SyncMessages.RegistryInconsistent);
            }

            SyncRegistryRules.Transition(previous, entry, kind, usedDataKeyIds);
            var names = SyncRegistryRules.Names(entry, keys);
            if (names is not null && SyncRegistryRules.Names(previous, keys) is { } previousNames)
            {
                SyncRegistryRules.NameTransition(previousNames, names, entry, kind);
            }

            usedDataKeyIds.Add(entry.DataKeyId);
            chain.Add(entry);
            if (RemovesDevice(previous, entry, deviceId))
            {
                break;
            }
        }

        var head = chain[^1];
        return new SyncRegistryVerificationModel
        {
            Head = head,
            HeadHash = HashOf(remote.Entries[chain.Count - 1]),
            Chain = chain,
            Added = Added(anchor, head, keys, deviceId),
            Removed = anchor.Devices.Where(device => !SyncRegistryRules.Contains(head.Devices, device.Id)).Select(device => device.Id).ToList(),
            Rotated = !string.Equals(anchor.DataKeyId, head.DataKeyId, StringComparison.Ordinal),
            ThisDeviceRemoved = deviceId is not null && !SyncRegistryRules.Contains(head.Devices, deviceId)
        };
    }

    private static SyncRegistryEntryModel Verified(SyncRegistryRecordModel record, SyncRegistryEntryModel previous, SyncDataKeysModel keys)
    {
        var payload = PayloadOf(record);
        var signature = SyncBase64.Decode(record.Signature, SyncSignature.Length);
        if (record.Proof is null)
        {
            var signer = previous.Devices.FirstOrDefault(device => SyncSignature.Verify(SyncPublicKeys.Import(device.SigningKey, SyncKeyUse.Signing), SyncSigned.Registre, payload, signature))
                ?? throw new SyncException(SyncMessages.UnknownDevice);
            var entry = SyncJson.Read<SyncRegistryEntryModel>(payload);
            return string.Equals(entry.Signer, signer.Id, StringComparison.Ordinal) && !IsJoin(entry)
                ? entry
                : throw new SyncException(SyncMessages.RegistryInconsistent);
        }

        var proofDataKey = keys.Find(previous.DataKeyId) ?? throw new SyncException(SyncMessages.MissingDataKey);
        var proof = SyncBase64.DecodeExact(record.Proof, ProofBytes);
        if (!CryptographicOperations.FixedTimeEquals(proof, ProofOf(proofDataKey, payload)))
        {
            throw new SyncException(SyncMessages.RegistryInconsistent);
        }

        var joined = SyncJson.Read<SyncRegistryEntryModel>(payload);
        var added = joined.Devices.FirstOrDefault(device => device is not null && string.Equals(device.Id, joined.Signer, StringComparison.Ordinal));
        if (!IsJoin(joined) || added is null || SyncRegistryRules.Contains(previous.Devices, added.Id))
        {
            throw new SyncException(SyncMessages.RegistryInconsistent);
        }

        return SyncSignature.Verify(SyncPublicKeys.Import(added.SigningKey, SyncKeyUse.Signing), SyncSigned.Registre, payload, signature)
            ? joined
            : throw new SyncException(SyncMessages.UnknownDevice);
    }

    private static bool RemovesDevice(SyncRegistryEntryModel previous, SyncRegistryEntryModel entry, string? deviceId) =>
        deviceId is not null && SyncRegistryRules.Contains(previous.Devices, deviceId) && !SyncRegistryRules.Contains(entry.Devices, deviceId);

    private static List<SyncRegistryEntryModel> Prefix(SyncRegistryFileModel remote, int anchor)
    {
        var chain = new SyncRegistryEntryModel[anchor + 1];
        for (var sequence = anchor; sequence >= 0; sequence--)
        {
            var entry = SyncJson.Read<SyncRegistryEntryModel>(PayloadOf(remote.Entries[sequence]));
            SyncRegistryRules.Structure(entry, sequence);
            var expectedPrevious = sequence == 0 ? string.Empty : HashOf(remote.Entries[sequence - 1]);
            if (!string.Equals(entry.Previous, expectedPrevious, StringComparison.Ordinal))
            {
                throw new SyncException(SyncMessages.RegistryInconsistent);
            }

            chain[sequence] = entry;
        }

        return [.. chain];
    }

    private static int? EndorsedSequence(SyncRegistryFileModel remote, SyncEndorsementKind kind, byte[] signingPublic, byte[] exchangePublic)
    {
        var name = SyncEnums.Name(kind);
        var endorsement = remote.Endorsements.FirstOrDefault(candidate => string.Equals(candidate.Kind, name, StringComparison.Ordinal));
        return endorsement is not null && Endorses(remote.Entries[endorsement.Sequence], endorsement, kind, signingPublic, exchangePublic)
            ? endorsement.Sequence
            : null;
    }

    private static bool Endorses(SyncRegistryRecordModel record, SyncEndorsementModel endorsement, SyncEndorsementKind kind, byte[] signingPublic, byte[] exchangePublic)
    {
        try
        {
            var payload = PayloadOf(record);
            var signature = SyncBase64.Decode(endorsement.Signature, SyncSignature.Length);
            return SyncSignature.Verify(signingPublic, SyncSigned.Aval, SHA256.HashData(payload), signature)
                && Carries(SyncJson.Read<SyncRegistryEntryModel>(payload), kind, signingPublic, exchangePublic);
        }
        catch (SyncException)
        {
            return false;
        }
    }

    private static string UnendorsedMessage(SyncRegistryFileModel remote, SyncEndorsementKind kind, byte[] signingPublic, byte[] exchangePublic)
    {
        if (RecordCarries(remote.Entries[^1], kind, signingPublic, exchangePublic))
        {
            return SyncMessages.RegistryInconsistent;
        }

        return remote.Entries.SkipLast(1).Any(record => RecordCarries(record, kind, signingPublic, exchangePublic))
            ? StaleMessage(kind)
            : kind == SyncEndorsementKind.Recovery ? SyncMessages.WrongRecoveryKey : SyncMessages.WrongPassphrase;
    }

    private static bool RecordCarries(SyncRegistryRecordModel record, SyncEndorsementKind kind, byte[] signingPublic, byte[] exchangePublic)
    {
        try
        {
            return Carries(SyncJson.Read<SyncRegistryEntryModel>(PayloadOf(record)), kind, signingPublic, exchangePublic);
        }
        catch (SyncException)
        {
            return false;
        }
    }

    private static string StaleMessage(SyncEndorsementKind kind) =>
        kind == SyncEndorsementKind.Recovery ? SyncMessages.StaleRecoveryKey : SyncMessages.StalePassphrase;

    private static bool Carries(SyncRegistryEntryModel entry, SyncEndorsementKind kind, byte[] signingPublic, byte[] exchangePublic)
    {
        var (signingKey, exchangeKey) = kind == SyncEndorsementKind.Recovery
            ? (entry.Recovery.SigningKey, entry.Recovery.ExchangeKey)
            : (entry.Passphrase?.SigningKey, entry.Passphrase?.ExchangeKey);
        return string.Equals(signingKey, SyncBase64.Encode(signingPublic), StringComparison.Ordinal)
            && string.Equals(exchangeKey, SyncBase64.Encode(exchangePublic), StringComparison.Ordinal);
    }

    private static IReadOnlyList<SyncDeviceAddedModel> Added(SyncRegistryEntryModel anchor, SyncRegistryEntryModel head, SyncDataKeysModel keys, string? deviceId)
    {
        var names = SyncRegistryRules.Names(head, keys);
        return head.Devices
            .Where(device => !SyncRegistryRules.Contains(anchor.Devices, device.Id) && !string.Equals(device.Id, deviceId, StringComparison.Ordinal))
            .Select(device => names?.FirstOrDefault(name => name.Id == device.Id) is { } name
                ? new SyncDeviceAddedModel(device.Id, SyncEnums.TryParse<SyncJoinMethod>(name.Method, out var method) ? method : null, name.AddedAt)
                : new SyncDeviceAddedModel(device.Id, null, head.At))
            .ToList();
    }

    private static void RequireShape(SyncRegistryFileModel remote)
    {
        if (remote.Format != SyncJson.CurrentFormat)
        {
            throw new SyncException(remote.Format > SyncJson.CurrentFormat ? SyncMessages.NewerFormat : SyncMessages.Invalid);
        }

        if (remote.Entries.Count > MaxEntries)
        {
            throw new SyncException(SyncMessages.ChainFull);
        }

        if (remote.Entries.Count == 0 || remote.Endorsements.Count > MaxEndorsements || remote.Entries.Any(record => record is null) || !EndorsementsAreWellFormed(remote))
        {
            throw new SyncException(SyncMessages.RegistryInconsistent);
        }
    }

    private static bool EndorsementsAreWellFormed(SyncRegistryFileModel remote)
    {
        var kinds = new HashSet<SyncEndorsementKind>();
        return remote.Endorsements.All(endorsement => endorsement is not null
            && SyncEnums.TryParse<SyncEndorsementKind>(endorsement.Kind, out var kind)
            && endorsement.Sequence >= 0
            && endorsement.Sequence < remote.Entries.Count
            && kinds.Add(kind));
    }

    private static bool IsJoin(SyncRegistryEntryModel entry) =>
        SyncEnums.TryParse<SyncRegistryKind>(entry.Kind, out var kind) && kind == SyncRegistryKind.Join;

    private static byte[] ProofOf(byte[] dataKey, byte[] payload) => HMACSHA256.HashData(SyncContentKeys.Proof(dataKey), SyncCanonical.Encode(payload));

    private static byte[] PayloadOf(SyncRegistryRecordModel record) => SyncBase64.Decode(record.Payload, MaxPayloadBytes);

    private static SyncRegistryVerificationModel Guard(Func<SyncRegistryVerificationModel> verify)
    {
        try
        {
            return verify();
        }
        catch (SyncException exception)
        {
            return SyncRegistryVerificationModel.Failure(exception.Message);
        }
    }
}
