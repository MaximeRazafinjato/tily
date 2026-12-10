using Tily.Core.Session;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed record SyncApplicationModel(
    string Backup,
    IReadOnlyList<SyncCategory> Categories,
    bool SettingsChanged,
    SessionModel? Session,
    IReadOnlyDictionary<string, string> Text,
    SyncQuarantineModel Quarantine,
    IReadOnlyList<string> Warnings);
