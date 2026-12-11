using Tily.Core.Sync.Content;

namespace Tily.Core.Sync;

public sealed record SyncReceivedVersionModel(long Version, string Blob, string Emitter);

public sealed record SyncPendingModel
{
    public required string Id { get; init; }

    public required SyncPreviewModel Preview { get; init; }

    public required IReadOnlyDictionary<SyncCategory, SyncReceivedVersionModel> Received { get; init; }

    public SyncPreferencesPayloadModel? Preferences { get; init; }

    public SyncShortcutsPayloadModel? Shortcuts { get; init; }

    public SyncSessionImportModel? Session { get; init; }

    public SyncSessionImportModel? ReceivedSession { get; init; }

    public bool Reinstate { get; init; }

    public bool SessionKept { get; init; }

    public long SessionVersion { get; init; }

    public string? LocalStructure { get; init; }
}
