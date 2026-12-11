namespace Tily.Core.Sync.Content;

public sealed record SyncPreviewModel(
    string Id,
    SyncPreviewSourceModel From,
    bool Automatic,
    IReadOnlyList<SyncPreviewCategoryModel> Categories,
    SyncPreviewSessionModel? Session,
    SyncPreviewSessionModel? Merge,
    string? MergeRefused,
    SyncApplyMode Mode,
    bool Reinstate,
    IReadOnlyList<SyncPreviewNoteModel> Notes,
    IReadOnlyList<SyncPreviewTextModel> Text,
    SyncPreviewAddressesModel? Addresses,
    IReadOnlyList<string> Conflicts,
    IReadOnlyList<string> Warnings);

public sealed record SyncPreviewSourceModel(string Name, string Fingerprint);

public sealed record SyncPreviewCategoryModel(string Category, long Version, IReadOnlyList<SyncPreviewChangeModel> Changes, int OmittedChanges);

public sealed record SyncPreviewChangeModel(string Key, string? Before, string? After);

public sealed record SyncPreviewCountModel(int Before, int After);

public sealed record SyncPreviewRenameModel(SyncSessionItemKind Kind, string Before, string After);

public sealed record SyncPreviewSessionModel(
    SyncPreviewCountModel Workspaces,
    SyncPreviewCountModel Tabs,
    SyncPreviewCountModel Panes,
    SyncPreviewCountModel BrowserPanes,
    IReadOnlyList<SyncPreviewRenameModel> Renames,
    IReadOnlyList<string> Added,
    IReadOnlyList<string> Removed,
    IReadOnlyList<string> Replaced,
    IReadOnlyList<SyncRewrittenPathModel> RewrittenPaths,
    IReadOnlyList<string> ClosedPanes,
    int RunningPanes,
    int NotesKept,
    int DetachedWindows);

public sealed record SyncPreviewNoteModel(SyncSessionItemKind Kind, string Name, string Text, int Length);

public sealed record SyncPreviewTextModel(string Pane, string Lines, int Bytes);

public sealed record SyncPreviewAddressesModel(int Panes, IReadOnlyList<string> Hosts);
