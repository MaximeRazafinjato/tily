namespace Tily.Core.Sync.Content;

public sealed record SyncSessionExportModel(
    SyncSessionPayloadModel Session,
    SyncAddressesPayloadModel Addresses,
    SyncNotesPayloadModel Notes,
    SyncTextPayloadModel Text,
    IReadOnlyDictionary<string, string> LocalIds);
