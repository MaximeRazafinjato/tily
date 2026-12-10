namespace Tily.Core.Sync.Local;

public sealed record SyncBackupModel(string Id, DateTimeOffset At, string Reason, IReadOnlyList<SyncCategory> Categories, bool TextOmitted);
