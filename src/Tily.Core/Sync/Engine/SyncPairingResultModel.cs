namespace Tily.Core.Sync.Engine;

public sealed record SyncPairingResultModel(IReadOnlyDictionary<SyncCategory, long> Heads, string Genesis);
