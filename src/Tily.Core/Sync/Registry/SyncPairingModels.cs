using Tily.Core.Sync.Content;

namespace Tily.Core.Sync.Registry;

public sealed record SyncPairingDepositModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required string Name { get; init; }
    public required string SigningKey { get; init; }
    public required string ExchangeKey { get; init; }
    public required string Nonce { get; init; }
    public required string Signature { get; init; }
    public required string Mac { get; init; }
}

public sealed record SyncPairingReplyModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required int RegistrySequence { get; init; }
    public required string RegistryHead { get; init; }
    public required IReadOnlyDictionary<string, long> Heads { get; init; }
    public required string Mac { get; init; }
}
