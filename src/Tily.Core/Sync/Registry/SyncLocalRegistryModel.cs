namespace Tily.Core.Sync.Registry;

public sealed record SyncLocalRegistryModel(
    IReadOnlyList<SyncRegistryRecordModel> Entries,
    IReadOnlyList<SyncEndorsementModel> Endorsements,
    string HeadHash,
    string? ReportedHash = null);
