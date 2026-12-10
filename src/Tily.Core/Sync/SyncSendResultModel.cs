using Tily.Core.Sync.Engine;

namespace Tily.Core.Sync;

public sealed record SyncSendResultModel(
    SyncRegistryUpdateModel Registry,
    IReadOnlyList<SyncUploadModel> Sent,
    IReadOnlyList<SyncCategory> Conflicts,
    IReadOnlyList<string> Warnings);
