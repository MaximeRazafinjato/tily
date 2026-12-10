using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

internal sealed record SyncMappedPaneModel(WorkspaceModel Workspace, TabModel Tab, PaneModel Pane);

internal sealed class SyncSessionMap
{
    public Dictionary<string, WorkspaceGroupModel> Groups { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, WorkspaceModel> Workspaces { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, SyncMappedPaneModel> Panes { get; } = new(StringComparer.Ordinal);

    public static string GroupId(int group) => $"g{group}";

    public static string WorkspaceId(int workspace) => $"w{workspace}";

    public static string TabId(int workspace, int tab) => $"w{workspace}t{tab}";

    public static string PaneId(int workspace, int tab, int pane) => $"w{workspace}t{tab}p{pane}";

    public static SyncSessionMap Of(SessionModel session)
    {
        var map = new SyncSessionMap();
        for (var group = 0; group < session.Groups.Count; group++)
        {
            map.Groups[GroupId(group)] = session.Groups[group];
        }

        for (var workspaceIndex = 0; workspaceIndex < session.Workspaces.Count; workspaceIndex++)
        {
            var workspace = session.Workspaces[workspaceIndex];
            map.Workspaces[WorkspaceId(workspaceIndex)] = workspace;
            for (var tabIndex = 0; tabIndex < workspace.Tabs.Count; tabIndex++)
            {
                var tab = workspace.Tabs[tabIndex];
                var panes = SplitTree.Panes(tab.Tree).ToList();
                for (var paneIndex = 0; paneIndex < panes.Count; paneIndex++)
                {
                    map.Panes[PaneId(workspaceIndex, tabIndex, paneIndex)] = new SyncMappedPaneModel(workspace, tab, panes[paneIndex]);
                }
            }
        }

        return map;
    }
}
