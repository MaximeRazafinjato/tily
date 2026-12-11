using Tily.Core.Sync.Registry;

namespace Tily.Core.Sync.Engine;

public sealed record SyncDeviceInfoModel(string Id, string Name, string Fingerprint, DateTimeOffset AddedAt, SyncJoinMethod? Method, bool Current);

public sealed record SyncRegistryUpdateModel(
    string Genesis,
    int Sequence,
    IReadOnlyList<SyncDeviceInfoModel> Devices,
    IReadOnlyList<SyncDeviceInfoModel> Added,
    IReadOnlyList<string> Removed,
    bool Rotated,
    bool ThisDeviceRemoved,
    bool PassphraseDefined);
