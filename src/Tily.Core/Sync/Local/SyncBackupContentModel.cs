using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

public sealed record SyncBackupContentModel(
    SyncBackupModel Backup,
    IReadOnlyDictionary<string, byte[]> SettingsFiles,
    SessionModel? Session,
    IReadOnlyDictionary<string, string> Text,
    SyncQuarantineModel Quarantine);
