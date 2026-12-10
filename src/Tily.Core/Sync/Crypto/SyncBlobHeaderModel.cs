namespace Tily.Core.Sync.Crypto;

public sealed record SyncBlobHeaderModel(SyncCategory Category, long Version, string Emitter, string DataKeyId);
