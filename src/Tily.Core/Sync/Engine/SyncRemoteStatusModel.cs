namespace Tily.Core.Sync.Engine;

public enum SyncRemoteStatus
{
    Empty,
    Initialized,
    Paired,
    ThisRemoved,
    KeysLost,
    RemoteMissing,
    Diverged
}

public sealed record SyncRemoteStatusModel(SyncRemoteStatus Status, SyncRegistryUpdateModel? Registry = null);
