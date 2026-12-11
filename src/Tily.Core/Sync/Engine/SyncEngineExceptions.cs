namespace Tily.Core.Sync.Engine;

public sealed class SyncRemoteStateException(SyncRemoteStatus status, string message) : SyncException(message)
{
    public SyncRemoteStatus Status { get; } = status;
}

public sealed class SyncStaleKeyException() : SyncException(SyncMessages.StaleKey);
