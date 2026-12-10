namespace Tily.Core.Sync.Engine;

public sealed record SyncRemoteVersionModel(long Version, string Emitter, string Blob);

public sealed record SyncRemoteVersionsModel(IReadOnlyDictionary<SyncCategory, SyncRemoteVersionModel> Categories)
{
    public long VersionOf(SyncCategory category) => Categories.GetValueOrDefault(category)?.Version ?? 0;
}
