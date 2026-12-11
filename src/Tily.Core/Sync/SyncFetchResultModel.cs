using Tily.Core.Settings;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed record SyncFetchRequestModel(SettingsModel Settings, bool Automatic = false, IReadOnlyCollection<string>? RunningPanes = null, int DetachedWindows = 0);

public sealed record SyncFetchResultModel(
    SyncRegistryUpdateModel Registry,
    SyncPendingModel? Pending,
    IReadOnlyList<string> Warnings,
    IReadOnlyList<SyncAlertKind> Alerts,
    bool UpToDate = false);
