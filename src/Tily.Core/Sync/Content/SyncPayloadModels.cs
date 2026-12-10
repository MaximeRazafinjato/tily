using System.Text.Json.Serialization;

namespace Tily.Core.Sync.Content;

public sealed record SyncPreferencesPayloadModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required SyncAppearancePayloadModel Appearance { get; init; }
    public required SyncNotificationsPayloadModel Notifications { get; init; }
    public required SyncGitPayloadModel Git { get; init; }
}

public sealed record SyncAppearancePayloadModel
{
    public required int FontSize { get; init; }
    public required string? Accent { get; init; }
    public required SyncAmbianceModel Ambiance { get; init; }
}

public sealed record SyncNotificationsPayloadModel
{
    public required bool WindowsToast { get; init; }
    public required string? Sound { get; init; }
    public required bool TaskbarFlash { get; init; }
    public required bool NotifyDone { get; init; }
    public required string? DoneSound { get; init; }
}

public sealed record SyncGitPayloadModel
{
    public required bool AutoFetch { get; init; }
}

public sealed record SyncShortcutsPayloadModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required string? Leader { get; init; }
    public required int? LeaderTimeoutSeconds { get; init; }
    public required IReadOnlyDictionary<string, SyncShortcutBindingModel>? Bindings { get; init; }
}

public sealed record SyncShortcutBindingModel
{
    public required string? Direct { get; init; }
    public required string? Leader { get; init; }
}

public sealed record SyncSessionPayloadModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required string Active { get; init; }
    public required IReadOnlyList<SyncGroupPayloadModel> Groups { get; init; }
    public required IReadOnlyList<SyncWorkspacePayloadModel> Workspaces { get; init; }
}

public sealed record SyncGroupPayloadModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string? Color { get; init; }
    public required bool Collapsed { get; init; }
}

public sealed record SyncWorkspacePayloadModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string? Group { get; init; }
    public required string? Color { get; init; }
    public required string Active { get; init; }
    public required IReadOnlyList<SyncTabPayloadModel> Tabs { get; init; }
}

public sealed record SyncTabPayloadModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required bool Manual { get; init; }
    public required string? Color { get; init; }
    public required string Active { get; init; }
    public required SyncNodePayloadModel Tree { get; init; }
}

public sealed record SyncNodePayloadModel
{
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SyncPanePayloadModel? Pane { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public string? Axis { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? Ratio { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SyncNodePayloadModel? A { get; init; }

    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public SyncNodePayloadModel? B { get; init; }
}

public sealed record SyncPanePayloadModel
{
    public required string Id { get; init; }
    public required string? Path { get; init; }
    public required bool Browser { get; init; }
}

public sealed record SyncAddressesPayloadModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required long SessionVersion { get; init; }
    public required IReadOnlyDictionary<string, string> Urls { get; init; }
}

public sealed record SyncNotesPayloadModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required long SessionVersion { get; init; }
    public required IReadOnlyList<SyncNotePayloadModel> Workspaces { get; init; }
    public required IReadOnlyList<SyncNotePayloadModel> Groups { get; init; }
}

public sealed record SyncNotePayloadModel
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Note { get; init; }
}

public sealed record SyncTextPayloadModel : ISyncFormatModel
{
    public required int Format { get; init; }
    public required long SessionVersion { get; init; }
    public required IReadOnlyDictionary<string, string> Panes { get; init; }
}
