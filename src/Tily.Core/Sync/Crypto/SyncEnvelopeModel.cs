namespace Tily.Core.Sync.Crypto;

public sealed record SyncEnvelopeModel
{
    public required string Recipient { get; init; }
    public required string EphemeralKey { get; init; }
    public required string Nonce { get; init; }
    public required string Ciphertext { get; init; }
    public required string Tag { get; init; }
}
