using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Engine;

internal sealed record SyncEngineStateModel(SyncRegistryFileModel File, SyncRegistryVerificationModel Verification, SyncDeviceKeysModel Device)
{
    public SyncRegistryEntryModel Head => Verification.Head!;

    public string HeadHash => Verification.HeadHash!;

    public bool Removed => Verification.ThisDeviceRemoved;

    public SyncDataKeysModel Keys => SyncEngineKeys.Of(Device);

    public byte[] DataKey => Device.DataKey(Head.DataKeyId) ?? throw new SyncException(SyncMessages.Undecryptable);
}

internal sealed record SyncRegistryChangeModel(
    SyncRegistryEntryModel Entry,
    byte[] SigningPrivate,
    byte[]? ProofKey,
    byte[] DataKey,
    Func<SyncRegistryFileModel, SyncRegistryFileModel> Endorsements,
    SyncDeviceKeysModel Device);

internal sealed record SyncCommitModel(SyncEngineStateModel? Base, SyncEngineStateModel State);

internal sealed record SyncBlobModel(SyncRemoteFileModel File, byte[] Content, SyncBlobHeaderModel? Header, string Hash, string? Error, bool StaleKey)
{
    public bool IsValid => Error is null && Header is not null;
}

internal sealed record SyncSecretPairsModel(SyncKeyPairModel Signing, SyncKeyPairModel Exchange)
{
    public static SyncSecretPairsModel FromSeed(byte[] seed, string purpose) =>
        new(SyncKeys.FromSeed(seed, purpose, SyncKeyUse.Signing), SyncKeys.FromSeed(seed, purpose, SyncKeyUse.Exchange));

    public SyncSecretKeysModel Public => new()
    {
        SigningKey = SyncBase64.Encode(Signing.PublicKey),
        ExchangeKey = SyncBase64.Encode(Exchange.PublicKey)
    };
}

internal static class SyncEngineKeys
{
    public static SyncDataKeysModel Of(SyncDeviceKeysModel device) =>
        new(device.DataKeys.Select(key => new SyncDataKeyModel(key.Id, key.Key)).ToList());

    public static SyncDataKeysModel Merge(SyncDataKeysModel keys, IEnumerable<SyncDataKeyModel> added) =>
        new(keys.Keys.Concat(added).DistinctBy(key => key.Id, StringComparer.Ordinal).ToList());

    public static SyncDeviceKeysModel With(SyncDeviceKeysModel device, IEnumerable<SyncDataKeyModel> keys, string currentId)
    {
        var ordered = keys.Where(key => key.Id != currentId).Concat(keys.Where(key => key.Id == currentId));
        return ordered.Aggregate(device, (current, key) => current.WithDataKey(key.Id, key.Key));
    }

    public static SyncDeviceKeysModel NewDevice(string deviceId, SyncDataKeysModel keys)
    {
        var device = new SyncDeviceKeysModel(deviceId, SyncKeys.NewSigning().PrivateKey, SyncKeys.NewExchange().PrivateKey, []);
        return keys.Keys.Aggregate(device, (current, key) => current.WithDataKey(key.Id, key.Key));
    }

    public static SyncRegistryDeviceModel RecordOf(SyncDeviceKeysModel device) => new()
    {
        Id = device.DeviceId,
        SigningKey = SyncBase64.Encode(SyncKeys.PublicKeyOf(device.SigningPrivate, SyncKeyUse.Signing)),
        ExchangeKey = SyncBase64.Encode(SyncKeys.PublicKeyOf(device.ExchangePrivate, SyncKeyUse.Exchange))
    };
}
