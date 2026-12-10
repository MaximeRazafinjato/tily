namespace Tily.Core.Sync.Engine;

public sealed record SyncUploadModel(SyncCategory Category, long Version, string Blob, bool Conflict);

public sealed record SyncRotatedCategoryModel(SyncCategory Category, long Version, string Blob, string? PreviousBlob, bool FromLocalExport);

public sealed record SyncRotationModel(
    string? RecoveryKey,
    IReadOnlyList<SyncRotatedCategoryModel> Categories,
    IReadOnlyList<SyncCategory> Deleted,
    IReadOnlyList<string> Warnings)
{
    public static SyncRotationModel Empty(string? recoveryKey) => new(recoveryKey, [], [], []);
}
