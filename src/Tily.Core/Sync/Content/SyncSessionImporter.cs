using System.Text.Json;
using Tily.Core.Browser;
using Tily.Core.Session;
using Tily.Core.Shell;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync.Content;

internal sealed class SyncSessionImporter(SyncPathContextModel paths)
{
    private readonly SyncSessionMap _map = new();
    private readonly List<SyncRewrittenPathModel> _rewritten = [];

    public static SyncSessionImportModel Import(SyncSessionPayloadModel payload, SyncReceivedExtrasModel extras, SessionModel? local, SyncPathContextModel paths, IReadOnlyCollection<string> acceptedUrls)
    {
        SyncSessionPayloadReader.Validate(payload);
        var importer = new SyncSessionImporter(paths);
        var session = importer.Build(payload, local);
        var applied = new SyncSessionExtras(importer._map, extras, acceptedUrls, false);
        applied.Apply();
        var notes = new SyncLocalNotes(session, applied.NotedWorkspaces, applied.NotedGroups);
        notes.Keep(local);
        RequireValid(session);

        var warnings = new List<string>(applied.Warnings);
        if (importer._rewritten.Count > 0)
        {
            warnings.Add(SyncSessionMessages.RewrittenPaths(importer._rewritten.Count));
        }

        if (notes.Overflow)
        {
            warnings.Add(SyncSessionMessages.NotesTooLong);
        }

        var tabs = session.Workspaces.SelectMany(workspace => workspace.Tabs).Select(tab => tab.Id).ToList();
        var quarantine = extras.Validate
            ? new SyncQuarantineModel { TextPanes = applied.Text.Keys.ToList() }
            : new SyncQuarantineModel
            {
                Workspaces = session.Workspaces.Select(workspace => workspace.Id).ToList(),
                Groups = session.Groups.Select(group => group.Id).ToList(),
                Tabs = tabs,
                WorkspaceNotes = applied.NotedWorkspaces.Where(id => session.Workspaces.Any(workspace => workspace.Id == id)).ToList(),
                GroupNotes = applied.NotedGroups.Where(id => session.Groups.Any(group => group.Id == id)).ToList(),
                TextPanes = applied.Text.Keys.ToList(),
                UrlPanes = applied.PendingUrls.Keys.ToList()
            };
        return Result(session, applied, quarantine, warnings) with { RewrittenPaths = importer._rewritten, NotesKept = notes.Kept };
    }

    public static SyncSessionImportModel ImportExtras(SessionModel local, SyncReceivedExtrasModel extras, IReadOnlyCollection<string> acceptedUrls)
    {
        var session = JsonSerializer.Deserialize<SessionModel>(JsonSerializer.Serialize(local, SessionRepository.JsonOptions), SessionRepository.JsonOptions)!;
        var applied = new SyncSessionExtras(SyncSessionMap.Of(session), extras, acceptedUrls, true);
        applied.Apply();
        RequireValid(session);

        var quarantine = extras.Validate
            ? new SyncQuarantineModel { TextPanes = applied.Text.Keys.ToList() }
            : new SyncQuarantineModel
            {
                Tabs = applied.RenamedTabs.ToList(),
                WorkspaceNotes = applied.NotedWorkspaces.ToList(),
                GroupNotes = applied.NotedGroups.ToList(),
                TextPanes = applied.Text.Keys.ToList(),
                UrlPanes = applied.PendingUrls.Keys.ToList()
            };
        return Result(session, applied, quarantine, applied.Warnings);
    }

    private static SyncSessionImportModel Result(SessionModel session, SyncSessionExtras applied, SyncQuarantineModel quarantine, IReadOnlyList<string> warnings) => new()
    {
        Session = session,
        Text = applied.Text,
        Urls = applied.Urls,
        PendingUrls = applied.PendingUrls,
        Quarantine = quarantine,
        Notes = applied.Notes,
        Applied = applied.Applied,
        Warnings = warnings
    };

    private static void RequireValid(SessionModel session)
    {
        if (!SessionValidator.Validate(session).IsValid)
        {
            throw new SyncException(SyncSessionMessages.InvalidSession);
        }
    }

    private SessionModel Build(SyncSessionPayloadModel payload, SessionModel? local)
    {
        var groups = payload.Groups.Select(BuildGroup).ToList();
        var workspaces = payload.Workspaces.Select(BuildWorkspace).ToList();
        return new SessionModel
        {
            Version = SessionLimits.CurrentVersion,
            Groups = groups,
            Workspaces = workspaces,
            Active = _map.Workspaces[payload.Active].Id,
            Sidebar = local?.Sidebar ?? SessionLimits.DefaultSidebarWidth,
            SidebarCollapsed = local?.SidebarCollapsed ?? false,
            ExplorerWidth = local?.ExplorerWidth ?? SessionLimits.DefaultExplorerWidth,
            GitGraph = local?.GitGraph,
            Favorites = local?.Favorites.ToList() ?? [],
            Closed = []
        };
    }

    private WorkspaceGroupModel BuildGroup(SyncGroupPayloadModel received)
    {
        var group = new WorkspaceGroupModel { Id = SessionFactory.NewId(), Name = received.Name, Color = received.Color, Collapsed = received.Collapsed };
        _map.Groups[received.Id] = group;
        return group;
    }

    private WorkspaceModel BuildWorkspace(SyncWorkspacePayloadModel received)
    {
        var workspace = new WorkspaceModel
        {
            Id = SessionFactory.NewId(),
            Name = received.Name,
            Color = received.Color,
            Group = received.Group is null ? null : _map.Groups[received.Group].Id
        };
        _map.Workspaces[received.Id] = workspace;
        var tabs = received.Tabs.Select(tab => (Received: tab, Built: BuildTab(tab, workspace))).ToList();
        workspace.Tabs = tabs.Select(tab => tab.Built).ToList();
        workspace.Active = tabs.First(tab => tab.Received.Id == received.Active).Built.Id;
        return workspace;
    }

    private TabModel BuildTab(SyncTabPayloadModel received, WorkspaceModel workspace)
    {
        var tab = new TabModel { Id = SessionFactory.NewId(), Name = received.Name, Manual = received.Manual, Color = received.Color };
        tab.Tree = BuildNode(received.Tree, workspace, tab);
        tab.Active = _map.Panes[received.Active].Pane.Id;
        return tab;
    }

    private SplitNodeModel BuildNode(SyncNodePayloadModel received, WorkspaceModel workspace, TabModel tab)
    {
        if (received.Pane is { } pane)
        {
            var built = new PaneModel
            {
                Id = SessionFactory.NewId(),
                Path = PathOf(pane.Path),
                Shell = ShellCatalog.DefaultShellId,
                Kind = pane.Browser ? SessionLimits.BrowserPaneKind : null,
                Url = pane.Browser ? BrowserAddress.Blank : null
            };
            _map.Panes[pane.Id] = new SyncMappedPaneModel(workspace, tab, built);
            return new SplitNodeModel { Pane = built };
        }

        var first = BuildNode(received.A!, workspace, tab);
        var second = BuildNode(received.B!, workspace, tab);
        return new SplitNodeModel { Axis = received.Axis, Ratio = received.Ratio, A = first, B = second };
    }

    private string PathOf(string? received)
    {
        if (received is null)
        {
            return paths.Home;
        }

        var decision = SyncPathPolicy.Check(received, paths);
        if (!decision.Accepted)
        {
            _rewritten.Add(new SyncRewrittenPathModel(decision.Shown!, decision.Reason!));
        }

        return decision.Path;
    }
}
