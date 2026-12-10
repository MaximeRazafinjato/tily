using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Engine;

public sealed record SyncPairingJoinModel(string DeviceId, string DeviceName, string Fingerprint, DateTimeOffset ExpiresAt)
{
    internal SyncKeyPairModel Signing { get; init; } = null!;
    internal SyncKeyPairModel Exchange { get; init; } = null!;
    internal byte[] Nonce { get; init; } = [];
    internal SyncPairingKeysModel Keys { get; init; } = null!;
}
