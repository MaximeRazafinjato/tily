using System.Text.Json.Serialization;
using Tily.Core.Session;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync.Content;

[JsonConverter(typeof(JsonStringEnumConverter<SyncSessionItemKind>))]
public enum SyncSessionItemKind
{
    [JsonStringEnumMemberName("workspace")] Workspace,
    [JsonStringEnumMemberName("group")] Group,
    [JsonStringEnumMemberName("tab")] Tab
}

public sealed record SyncRewrittenPathModel(string Shown, string Reason);

public sealed record SyncReceivedNoteModel(SyncSessionItemKind Kind, string Name, string Note);

public sealed record SyncSessionImportModel
{
    public required SessionModel Session { get; init; }

    public IReadOnlyDictionary<string, string> Text { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> Urls { get; init; } = new Dictionary<string, string>();

    public IReadOnlyDictionary<string, string> PendingUrls { get; init; } = new Dictionary<string, string>();

    public SyncQuarantineModel Quarantine { get; init; } = SyncQuarantineModel.Empty;

    public IReadOnlyList<SyncRewrittenPathModel> RewrittenPaths { get; init; } = [];

    public IReadOnlyList<SyncReceivedNoteModel> Notes { get; init; } = [];

    public int NotesKept { get; init; }

    public IReadOnlySet<SyncCategory> Applied { get; init; } = new HashSet<SyncCategory>();

    public IReadOnlyList<string> Warnings { get; init; } = [];
}
