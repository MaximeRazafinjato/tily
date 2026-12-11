namespace Tily.Core.Sync.Content;

public sealed record SyncSessionMergeModel(SyncSessionImportModel Import, IReadOnlyList<string> Added, IReadOnlyList<string> Replaced);
