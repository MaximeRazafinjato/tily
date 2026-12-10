namespace Tily.Core.Sync.Engine;

public sealed record SyncReceivedModel(SyncCategory Category, long Version, string Emitter, string Blob, byte[] Payload);
