using Tily.Core.Appearance;
using Tily.Core.Browser;

namespace Tily.Core.Session;

public sealed record ValidationResultModel(bool IsValid, string? Error)
{
    public static ValidationResultModel Ok() => new(true, null);
    public static ValidationResultModel Fail(string error) => new(false, error);
}

public static class SessionValidator
{
    public static ValidationResultModel Validate(SessionModel? session)
    {
        if (session is null || session.Version != SessionLimits.CurrentVersion)
        {
            return ValidationResultModel.Fail("Format de session incorrect.");
        }

        var nodeCount = 0;
        foreach (var workspace in session.Workspaces)
        {
            var workspaceResult = ValidateWorkspace(workspace, ref nodeCount);
            if (!workspaceResult.IsValid)
            {
                return workspaceResult;
            }
        }

        var groupsResult = ValidateGroups(session);
        if (!groupsResult.IsValid)
        {
            return groupsResult;
        }

        if (!LiveIdsAreUnique(session))
        {
            return ValidationResultModel.Fail("Identifiant en double dans la session.");
        }

        var activeIsValid = session.Workspaces.Count == 0 ? string.IsNullOrEmpty(session.Active) : session.Workspaces.Any(workspace => workspace.Id == session.Active);
        if (!activeIsValid)
        {
            return ValidationResultModel.Fail("Workspace actif invalide.");
        }

        var closedResult = ValidateClosed(session, ref nodeCount);
        if (!closedResult.IsValid)
        {
            return closedResult;
        }

        if (session.Favorites.Count > SessionLimits.MaxFavorites || session.Favorites.Any(favorite => string.IsNullOrWhiteSpace(favorite) || favorite.Length > SessionLimits.MaxFavoriteLength))
        {
            return ValidationResultModel.Fail("Favoris invalides.");
        }

        session.Favorites = session.Favorites.Distinct().ToList();
        session.Sidebar = Math.Clamp(session.Sidebar, SessionLimits.MinSidebarWidth, SessionLimits.MaxSidebarWidth);
        session.ExplorerWidth = Math.Clamp(session.ExplorerWidth, SessionLimits.MinExplorerWidth, SessionLimits.MaxExplorerWidth);
        session.GitGraph = ClampGitGraph(session.GitGraph ?? new GitGraphLayoutModel());
        return ValidationResultModel.Ok();
    }

    private static bool LiveIdsAreUnique(SessionModel session)
    {
        var tabs = session.Workspaces.SelectMany(workspace => workspace.Tabs).ToList();
        var ids = session.Workspaces.Select(workspace => workspace.Id)
            .Concat(session.Groups.Select(group => group.Id))
            .Concat(tabs.Select(tab => tab.Id))
            .Concat(tabs.SelectMany(tab => SplitTree.Panes(tab.Tree)).Select(pane => pane.Id))
            .ToList();
        return AreDistinct(ids);
    }

    private static bool AreDistinct(IReadOnlyCollection<string> ids) => ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() == ids.Count;

    private static GitGraphLayoutModel ClampGitGraph(GitGraphLayoutModel layout)
    {
        static int Column(int width) => Math.Clamp(width, SessionLimits.MinGitColumnWidth, SessionLimits.MaxGitColumnWidth);

        layout.ReferencesWidth = Math.Clamp(layout.ReferencesWidth, SessionLimits.MinGitReferencesWidth, SessionLimits.MaxGitReferencesWidth);
        layout.LabelsWidth = Column(layout.LabelsWidth);
        layout.GraphWidth = Column(layout.GraphWidth);
        layout.AuthorWidth = Column(layout.AuthorWidth);
        layout.DateWidth = Column(layout.DateWidth);
        return layout;
    }

    private static ValidationResultModel ValidateGroups(SessionModel session)
    {
        foreach (var group in session.Groups)
        {
            if (!SessionIds.IsValid(group.Id) || group.Name is null)
            {
                return ValidationResultModel.Fail("Groupe de workspaces invalide.");
            }

            if (group.Note?.Length > SessionLimits.MaxNoteChars)
            {
                return ValidationResultModel.Fail("Note du groupe trop longue.");
            }

            group.Name = SessionNames.Clean(group.Name);
            group.Color = HexColor.Normalize(group.Color);
        }

        if (!AreDistinct(session.Groups.Select(group => group.Id).ToList()))
        {
            return ValidationResultModel.Fail("Groupe de workspaces en double.");
        }

        var groupIds = session.Groups.Select(group => group.Id).ToHashSet();
        foreach (var workspace in session.Workspaces.Where(workspace => workspace.Group is not null && !groupIds.Contains(workspace.Group)))
        {
            workspace.Group = null;
        }

        if (!GroupsAreContiguous(session.Workspaces))
        {
            return ValidationResultModel.Fail("Les workspaces d’un groupe doivent se suivre.");
        }

        var usedGroupIds = session.Workspaces.Select(workspace => workspace.Group).OfType<string>().ToHashSet();
        session.Groups = session.Groups.Where(group => usedGroupIds.Contains(group.Id)).ToList();
        return ValidationResultModel.Ok();
    }

    private static bool GroupsAreContiguous(List<WorkspaceModel> workspaces)
    {
        var closedGroups = new HashSet<string>();
        string? currentGroup = null;
        foreach (var workspace in workspaces)
        {
            if (workspace.Group == currentGroup)
            {
                continue;
            }

            if (currentGroup is not null)
            {
                closedGroups.Add(currentGroup);
            }

            if (workspace.Group is not null && closedGroups.Contains(workspace.Group))
            {
                return false;
            }

            currentGroup = workspace.Group;
        }

        return true;
    }

    private static ValidationResultModel ValidateClosed(SessionModel session, ref int nodeCount)
    {
        if (session.Closed.Count > SessionLimits.MaxClosedTabs)
        {
            session.Closed = session.Closed.Skip(session.Closed.Count - SessionLimits.MaxClosedTabs).ToList();
        }

        foreach (var closed in session.Closed)
        {
            closed.WorkspaceGroup = string.IsNullOrEmpty(closed.WorkspaceGroup) ? null : closed.WorkspaceGroup;

            if (!SessionIds.IsValid(closed.WorkspaceId) || closed.WorkspaceName is null || closed.Index < 0 || (closed.Text is not null && closed.Text.Any(pair => !SessionIds.IsValid(pair.Key) || pair.Value is null || pair.Value.Length > SessionLimits.MaxClosedTextChars)) || closed.WorkspaceNote?.Length > SessionLimits.MaxNoteChars)
            {
                return ValidationResultModel.Fail("Onglet fermé invalide.");
            }

            closed.WorkspaceName = SessionNames.Clean(closed.WorkspaceName);
            var tabResult = ValidateTab(closed.Tab, ref nodeCount);
            if (!tabResult.IsValid)
            {
                return tabResult;
            }
        }

        return ValidationResultModel.Ok();
    }

    private static ValidationResultModel ValidateWorkspace(WorkspaceModel workspace, ref int nodeCount)
    {
        if (!SessionIds.IsValid(workspace.Id) || workspace.Name is null || workspace.Tabs.Count == 0)
        {
            return ValidationResultModel.Fail("Workspace invalide.");
        }

        if (workspace.Note?.Length > SessionLimits.MaxNoteChars)
        {
            return ValidationResultModel.Fail("Note du workspace trop longue.");
        }

        workspace.Name = SessionNames.Clean(workspace.Name);
        workspace.Color = HexColor.Normalize(workspace.Color);

        foreach (var tab in workspace.Tabs)
        {
            var tabResult = ValidateTab(tab, ref nodeCount);
            if (!tabResult.IsValid)
            {
                return tabResult;
            }
        }

        return workspace.Tabs.Any(tab => tab.Id == workspace.Active)
            ? ValidationResultModel.Ok()
            : ValidationResultModel.Fail("Onglet actif invalide.");
    }

    private static ValidationResultModel ValidateTab(TabModel tab, ref int nodeCount)
    {
        if (!SessionIds.IsValid(tab.Id) || tab.Name is null)
        {
            return ValidationResultModel.Fail("Onglet invalide.");
        }

        if (tab.Panel is not null && !SessionLimits.Panels.Contains(tab.Panel))
        {
            tab.Panel = null;
        }

        tab.Name = SessionNames.Clean(tab.Name);
        tab.Owner = ValidOwner(tab.Owner);
        tab.Color = HexColor.Normalize(tab.Color);
        var treeResult = ValidateTree(tab.Tree, 0, ref nodeCount);
        if (!treeResult.IsValid)
        {
            return treeResult;
        }

        return SplitTree.Panes(tab.Tree).Any(pane => pane.Id == tab.Active)
            ? ValidationResultModel.Ok()
            : ValidationResultModel.Fail("Pane actif invalide.");
    }

    private static ValidationResultModel ValidateTree(SplitNodeModel? node, int depth, ref int nodeCount)
    {
        if (node is null || ++nodeCount > SessionLimits.MaxNodes || depth > SessionLimits.MaxDepth)
        {
            return ValidationResultModel.Fail("Disposition invalide.");
        }

        if (node.IsLeaf)
        {
            var pane = node.Pane!;
            pane.Owner = ValidOwner(pane.Owner);
            NormalizeBrowser(pane);
            return !SessionIds.IsValid(pane.Id) || pane.Path is null || string.IsNullOrEmpty(pane.Shell)
                ? ValidationResultModel.Fail("Pane invalide.")
                : ValidationResultModel.Ok();
        }

        if (node.Axis is not ("x" or "y") || node.Ratio is null || node.Ratio < SessionLimits.MinRatio || node.Ratio > SessionLimits.MaxRatio)
        {
            return ValidationResultModel.Fail("Split invalide.");
        }

        var left = ValidateTree(node.A, depth + 1, ref nodeCount);
        return left.IsValid ? ValidateTree(node.B, depth + 1, ref nodeCount) : left;
    }

    private static string? ValidOwner(string? owner) =>
        string.IsNullOrWhiteSpace(owner) || owner.Length > SessionLimits.MaxOwnerLength ? null : owner;

    private static void NormalizeBrowser(PaneModel pane)
    {
        if (pane.Kind != SessionLimits.BrowserPaneKind)
        {
            pane.Kind = null;
            pane.Url = null;
            pane.Viewport = null;
            return;
        }

        pane.Url = pane.Url is { Length: <= BrowserAddress.MaxLength } url && BrowserAddress.IsAllowed(url) ? url : BrowserAddress.Blank;
        pane.Viewport = pane.Viewport is BrowserViewports.Desktop or BrowserViewports.Mobile ? pane.Viewport : null;
    }
}
