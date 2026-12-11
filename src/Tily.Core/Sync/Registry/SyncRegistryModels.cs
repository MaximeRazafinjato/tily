using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Registry;

public sealed record SyncRegistryFileModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required IReadOnlyList<SyncRegistryRecordModel> Entries { get; init; }
    public required IReadOnlyList<SyncEndorsementModel> Endorsements { get; init; }
}

public sealed record SyncRegistryRecordModel
{
    public required string Payload { get; init; }
    public required string Signature { get; init; }
    public string? Proof { get; init; }
}

public sealed record SyncEndorsementModel
{
    public required string Kind { get; init; }
    public required int Sequence { get; init; }
    public required string Signature { get; init; }
}

public sealed record SyncRegistryEntryModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required int Sequence { get; init; }
    public required string Previous { get; init; }
    public required string Kind { get; init; }
    public required string Signer { get; init; }
    public required DateTimeOffset At { get; init; }
    public required string DataKeyId { get; init; }
    public required IReadOnlyList<SyncRegistryDeviceModel> Devices { get; init; }
    public required string Names { get; init; }
    public required SyncSecretKeysModel Recovery { get; init; }
    public required SyncPassphraseKeysModel? Passphrase { get; init; }
}

public sealed record SyncRegistryDeviceModel
{
    public required string Id { get; init; }
    public required string SigningKey { get; init; }
    public required string ExchangeKey { get; init; }
}

public sealed record SyncSecretKeysModel
{
    public required string SigningKey { get; init; }
    public required string ExchangeKey { get; init; }
}

public sealed record SyncPassphraseKeysModel
{
    public required string Salt { get; init; }
    public required int Iterations { get; init; }
    public required string SigningKey { get; init; }
    public required string ExchangeKey { get; init; }
}

public sealed record SyncDeviceNameModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required DateTimeOffset AddedAt { get; init; }
    public required string? Method { get; init; }
}

public sealed record SyncKeyringFileModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required string Payload { get; init; }
    public required string Signature { get; init; }
}

public sealed record SyncKeyringModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required string Signer { get; init; }
    public required int RegistrySequence { get; init; }
    public required string RegistryHead { get; init; }
    public required string DataKeyId { get; init; }
    public required IReadOnlyList<SyncEnvelopeModel> Envelopes { get; init; }
    public required string Previous { get; init; }
}

public sealed record SyncPreviousKeyModel
{
    public required string Id { get; init; }
    public required string Key { get; init; }
}
