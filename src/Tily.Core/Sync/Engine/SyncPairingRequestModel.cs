namespace Tily.Core.Sync.Engine;

public sealed record SyncPairingRequestModel(string Id, string Name, string Fingerprint)
{
    internal string SigningKey { get; init; } = string.Empty;
    internal string ExchangeKey { get; init; } = string.Empty;
    internal byte[] Nonce { get; init; } = [];
}
