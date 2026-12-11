using System.Text.Json.Serialization;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

public sealed record SyncQuarantineModel
{
    public const int MaxIdsPerKind = 1024;

    public static readonly SyncQuarantineModel Empty = new();

    public IReadOnlyList<string> Workspaces { get; init; } = [];

    public IReadOnlyList<string> Groups { get; init; } = [];

    public IReadOnlyList<string> Tabs { get; init; } = [];

    public IReadOnlyList<string> WorkspaceNotes { get; init; } = [];

    public IReadOnlyList<string> GroupNotes { get; init; } = [];

    public IReadOnlyList<string> TextPanes { get; init; } = [];

    public IReadOnlyList<string> UrlPanes { get; init; } = [];

    [JsonIgnore]
    public int Count => AllLists().Sum(ids => ids?.Count ?? 0);

    [JsonIgnore]
    public int ValidatableCount => Count - (TextPanes?.Count ?? 0);

    [JsonIgnore]
    public bool IsEmpty => Count == 0;

    public IReadOnlyList<string> Of(SyncReleaseKind kind) => kind switch
    {
        SyncReleaseKind.Workspace => Workspaces,
        SyncReleaseKind.Group => Groups,
        SyncReleaseKind.Tab => Tabs,
        SyncReleaseKind.WorkspaceNote => WorkspaceNotes,
        SyncReleaseKind.GroupNote => GroupNotes,
        SyncReleaseKind.PaneText => TextPanes,
        SyncReleaseKind.PaneUrl => UrlPanes,
        _ => throw UnknownKind()
    };

    public bool Contains(SyncReleaseKind kind, string id) => Of(kind).Contains(id, StringComparer.OrdinalIgnoreCase);

    public SyncQuarantineModel Without(SyncReleaseKind kind, string id) =>
        Replace(kind, Of(kind).Where(candidate => !string.Equals(candidate, id, StringComparison.OrdinalIgnoreCase)).ToList());

    public SyncQuarantineModel Inherit(SyncReleaseKind kind, IReadOnlyDictionary<string, string> successors)
    {
        var heirs = successors
            .Where(pair => Contains(kind, pair.Key) && SessionIds.IsValid(pair.Value) && !Contains(kind, pair.Value))
            .Select(pair => pair.Value)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return heirs.Count == 0 ? this : Replace(kind, [.. Of(kind), .. heirs]);
    }

    public SyncQuarantineModel Within(IReadOnlySet<string> ids)
    {
        var kept = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        return Map(list => list.Where(kept.Contains).ToList());
    }

    public SyncQuarantineModel Within(SessionModel session) => Within(IdsOf(session));

    public static IReadOnlySet<string> IdsOf(SessionModel session)
    {
        var tabs = session.Workspaces.SelectMany(workspace => workspace.Tabs).Concat(session.Closed.Select(closed => closed.Tab)).ToList();
        return session.Workspaces.Select(workspace => workspace.Id)
            .Concat(session.Groups.Select(group => group.Id))
            .Concat(session.Closed.Select(closed => closed.WorkspaceId))
            .Concat(session.Closed.Select(closed => closed.WorkspaceGroup).OfType<string>())
            .Concat(session.Closed.SelectMany(closed => closed.Text?.Keys ?? Enumerable.Empty<string>()))
            .Concat(tabs.Select(tab => tab.Id))
            .Concat(tabs.SelectMany(tab => SplitTree.Panes(tab.Tree)).Select(pane => pane.Id))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
    }

    public SyncQuarantineModel Merge(SyncQuarantineModel other)
    {
        var merged = Normalized();
        var addition = other.Normalized();
        foreach (var kind in Enum.GetValues<SyncReleaseKind>())
        {
            var ids = Clean([.. merged.Of(kind), .. addition.Of(kind)]);
            if (ids.Count > MaxIdsPerKind)
            {
                throw new SyncException("Trop d'éléments reçus en attente de validation : réception refusée.");
            }

            merged = merged.Replace(kind, ids);
        }

        return merged;
    }

    public SyncQuarantineModel Normalized() => Map(Clean);

    private SyncQuarantineModel Replace(SyncReleaseKind kind, IReadOnlyList<string> ids) => kind switch
    {
        SyncReleaseKind.Workspace => this with { Workspaces = ids },
        SyncReleaseKind.Group => this with { Groups = ids },
        SyncReleaseKind.Tab => this with { Tabs = ids },
        SyncReleaseKind.WorkspaceNote => this with { WorkspaceNotes = ids },
        SyncReleaseKind.GroupNote => this with { GroupNotes = ids },
        SyncReleaseKind.PaneText => this with { TextPanes = ids },
        SyncReleaseKind.PaneUrl => this with { UrlPanes = ids },
        _ => throw UnknownKind()
    };

    private SyncQuarantineModel Map(Func<IReadOnlyList<string>, IReadOnlyList<string>> transform) => new()
    {
        Workspaces = transform(Workspaces ?? []),
        Groups = transform(Groups ?? []),
        Tabs = transform(Tabs ?? []),
        WorkspaceNotes = transform(WorkspaceNotes ?? []),
        GroupNotes = transform(GroupNotes ?? []),
        TextPanes = transform(TextPanes ?? []),
        UrlPanes = transform(UrlPanes ?? [])
    };

    private IEnumerable<IReadOnlyList<string>?> AllLists() => [Workspaces, Groups, Tabs, WorkspaceNotes, GroupNotes, TextPanes, UrlPanes];

    private static IReadOnlyList<string> Clean(IReadOnlyList<string> ids) =>
        ids.Where(SessionIds.IsValid).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

    private static ArgumentOutOfRangeException UnknownKind() => new(null, "Type d'élément en quarantaine inconnu.");
}
