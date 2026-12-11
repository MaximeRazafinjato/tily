using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Engine;

public sealed record SyncRemovalModel(string Name, DateTimeOffset At);

public sealed record SyncJoinReviewModel(
    SyncJoinMethod Method,
    IReadOnlyList<SyncDeviceInfoModel> Devices,
    IReadOnlyList<SyncRemovalModel> Removals,
    DateTimeOffset ExpiresAt)
{
    internal int Sequence { get; init; }
    internal string HeadHash { get; init; } = string.Empty;
    internal SyncDataKeysModel Keys { get; init; } = SyncDataKeysModel.Empty;
}
