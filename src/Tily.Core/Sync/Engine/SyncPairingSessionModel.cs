using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Engine;

public sealed record SyncPairingSessionModel(string Code, DateTimeOffset ExpiresAt)
{
    internal SyncPairingKeysModel Keys { get; init; } = null!;
}
