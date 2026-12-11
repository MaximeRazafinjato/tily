using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

public sealed record SyncPreviewCategoryInputModel(SyncCategory Category, long Version, byte[]? Local, byte[]? Received);

public sealed record SyncPreviewInputModel
{
    public required string Id { get; init; }

    public required string FromName { get; init; }

    public required string FromFingerprint { get; init; }

    public bool Automatic { get; init; }

    public IReadOnlyList<SyncPreviewCategoryInputModel> Categories { get; init; } = [];

    public SessionModel? LocalSession { get; init; }

    public SyncSessionImportModel? Session { get; init; }

    public SyncSessionMergeModel? Merge { get; init; }

    public string? MergeRefused { get; init; }

    public bool Reinstate { get; init; }

    public IReadOnlyCollection<string> RunningPanes { get; init; } = [];

    public int DetachedWindows { get; init; }

    public IReadOnlyList<SyncCategory> Conflicts { get; init; } = [];

    public IReadOnlyList<string> Warnings { get; init; } = [];
}
