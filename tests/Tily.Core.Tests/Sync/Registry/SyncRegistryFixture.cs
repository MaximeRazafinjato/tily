using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Tests.Sync.Registry;

internal sealed class SyncRegistryFixture
{
    public static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private SyncPassphraseKeysModel? _passphrase;

    public SyncRegistryFileModel File { get; set; } = new() { Format = 1, Entries = [], Endorsements = [] };
    public List<SyncDataKeyModel> DataKeys { get; private init; } = [];
    public List<SyncTestDevice> Members { get; private init; } = [];
    public List<SyncDeviceNameModel> Names { get; private init; } = [];
    public SyncKeyPairModel RecoverySigning { get; private set; } = null!;
    public SyncKeyPairModel RecoveryExchange { get; private set; } = null!;
    public SyncKeyPairModel? PassphraseSigning { get; private set; }
    public SyncKeyPairModel? PassphraseExchange { get; private set; }

    public byte[] DataKey => DataKeys[^1].Key;
    public string DataKeyId => DataKeys[^1].Id;
    public SyncDataKeysModel Keys => new(DataKeys.ToList());
    public string HeadHash => SyncRegistryChain.HashOf(File.Entries[^1]);
    public SyncRegistryEntryModel Head => SyncJson.Read<SyncRegistryEntryModel>(Convert.FromBase64String(File.Entries[^1].Payload));

    public static SyncRegistryFixture Genesis(SyncTestDevice first)
    {
        var fixture = new SyncRegistryFixture();
        fixture.NewDataKey();
        fixture.NewRecovery();
        fixture.Members.Add(first);
        fixture.Names.Add(NameOf(first, null, 0));
        fixture.Commit(fixture.Entry(SyncRegistryKind.Genesis, first), first.Signing.PrivateKey);
        fixture.File = SyncRegistryChain.Endorse(fixture.File, SyncEndorsementKind.Recovery, 0, fixture.RecoverySigning.PrivateKey);
        return fixture;
    }

    public SyncRegistryFixture Fork() => new()
    {
        File = File,
        DataKeys = [.. DataKeys],
        Members = [.. Members],
        Names = [.. Names],
        RecoverySigning = RecoverySigning,
        RecoveryExchange = RecoveryExchange,
        PassphraseSigning = PassphraseSigning,
        PassphraseExchange = PassphraseExchange,
        _passphrase = _passphrase
    };

    public SyncLocalRegistryModel Local() => new(File.Entries.ToList(), File.Endorsements.ToList(), HeadHash);

    public void Pair(SyncTestDevice signer, SyncTestDevice added)
    {
        Members.Add(added);
        Names.Add(NameOf(added, SyncJoinMethod.Code, File.Entries.Count));
        Commit(Entry(SyncRegistryKind.Pair, signer), signer.Signing.PrivateKey);
    }

    public void Join(SyncTestDevice added, SyncJoinMethod method)
    {
        var previousDataKey = DataKey;
        Members.Add(added);
        Names.Add(NameOf(added, method, File.Entries.Count));
        Commit(Entry(SyncRegistryKind.Join, added), added.Signing.PrivateKey, previousDataKey);
    }

    public void Remove(SyncTestDevice signer, SyncTestDevice removed, bool renewSecrets = true)
    {
        Members.Remove(removed);
        Names.RemoveAll(name => name.Id == removed.Id);
        NewDataKey();
        if (renewSecrets)
        {
            NewRecovery();
            _passphrase = null;
            PassphraseSigning = null;
            PassphraseExchange = null;
        }

        Commit(Entry(SyncRegistryKind.Remove, signer), signer.Signing.PrivateKey);
        if (renewSecrets)
        {
            File = SyncRegistryChain.Endorse(File, SyncEndorsementKind.Recovery, File.Entries.Count - 1, RecoverySigning.PrivateKey);
            File = SyncRegistryChain.WithoutEndorsement(File, SyncEndorsementKind.Passphrase);
        }
    }

    public void SetPassphrase(SyncTestDevice signer, bool rotate = true)
    {
        var seed = SyncKeys.NewDataKey();
        PassphraseSigning = SyncKeys.FromSeed(seed, SyncSecrets.PassphrasePurpose, SyncKeyUse.Signing);
        PassphraseExchange = SyncKeys.FromSeed(seed, SyncSecrets.PassphrasePurpose, SyncKeyUse.Exchange);
        _passphrase = new SyncPassphraseKeysModel
        {
            Salt = Convert.ToBase64String(SyncSecrets.NewSalt()),
            Iterations = SyncSecrets.MinPassphraseIterations,
            SigningKey = Convert.ToBase64String(PassphraseSigning.PublicKey),
            ExchangeKey = Convert.ToBase64String(PassphraseExchange.PublicKey)
        };
        if (rotate)
        {
            NewDataKey();
        }

        Commit(Entry(SyncRegistryKind.Passphrase, signer), signer.Signing.PrivateKey);
        File = SyncRegistryChain.Endorse(File, SyncEndorsementKind.Passphrase, File.Entries.Count - 1, PassphraseSigning.PrivateKey);
    }

    public void RenewRecovery(SyncTestDevice signer)
    {
        NewDataKey();
        NewRecovery();
        Commit(Entry(SyncRegistryKind.Recovery, signer), signer.Signing.PrivateKey);
        File = SyncRegistryChain.Endorse(File, SyncEndorsementKind.Recovery, File.Entries.Count - 1, RecoverySigning.PrivateKey);
    }

    public void Rename(SyncTestDevice signer, string name)
    {
        var index = Names.FindIndex(candidate => candidate.Id == signer.Id);
        Names[index] = Names[index] with { Name = name };
        Commit(Entry(SyncRegistryKind.Rename, signer), signer.Signing.PrivateKey);
    }

    public SyncRegistryEntryModel Entry(SyncRegistryKind kind, SyncTestDevice signer)
    {
        var sequence = File.Entries.Count;
        return new SyncRegistryEntryModel
        {
            Format = 1,
            Sequence = sequence,
            Previous = sequence == 0 ? string.Empty : HashOf(File.Entries[^1]),
            Kind = SyncEnums.Name(kind),
            Signer = signer.Id,
            At = Start.AddMinutes(sequence),
            DataKeyId = DataKeyId,
            Devices = Members.Select(member => member.Public).ToList(),
            Names = SealNames(Names, sequence),
            Recovery = new SyncSecretKeysModel
            {
                SigningKey = Convert.ToBase64String(RecoverySigning.PublicKey),
                ExchangeKey = Convert.ToBase64String(RecoveryExchange.PublicKey)
            },
            Passphrase = _passphrase
        };
    }

    public string SealNames(IReadOnlyList<SyncDeviceNameModel> names, int sequence) => SyncRegistryNames.Seal(DataKey, sequence, names.ToList());

    public void Commit(SyncRegistryEntryModel entry, byte[] signingPrivate, byte[]? previousDataKey = null) =>
        File = SyncRegistryChain.Append(File, entry, signingPrivate, previousDataKey);

    public void CommitUnchecked(byte[] payload, byte[] signingPrivate, string? proof = null) =>
        File = File with
        {
            Entries =
            [
                .. File.Entries,
                new SyncRegistryRecordModel
                {
                    Payload = Convert.ToBase64String(payload),
                    Signature = Convert.ToBase64String(SyncSignature.Sign(signingPrivate, SyncSigned.Registre, payload)),
                    Proof = proof
                }
            ]
        };

    public void NewDataKey()
    {
        var key = SyncKeys.NewDataKey();
        DataKeys.Add(new SyncDataKeyModel(SyncKeys.DataKeyIdOf(key), key));
    }

    private void NewRecovery()
    {
        var seed = SyncSecrets.RecoverySeed(SyncSecrets.NewRecoveryKey());
        RecoverySigning = SyncKeys.FromSeed(seed, SyncSecrets.RecoveryPurpose, SyncKeyUse.Signing);
        RecoveryExchange = SyncKeys.FromSeed(seed, SyncSecrets.RecoveryPurpose, SyncKeyUse.Exchange);
    }

    private static string HashOf(SyncRegistryRecordModel record) => SyncRegistryChain.HashOf(record);

    private static SyncDeviceNameModel NameOf(SyncTestDevice device, SyncJoinMethod? method, int sequence) => new()
    {
        Id = device.Id,
        Name = device.Name,
        AddedAt = Start.AddMinutes(sequence),
        Method = method is { } known ? SyncEnums.Name(known) : null
    };
}
