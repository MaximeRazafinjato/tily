using Tily.Core.Appearance;
using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

internal static class SyncSessionPayloadReader
{
    private static readonly string[] Axes = ["x", "y"];

    public static void Validate(SyncSessionPayloadModel payload)
    {
        if (payload.Format != SyncJson.CurrentFormat || payload.Workspaces.Count == 0 || payload.Workspaces.Any(workspace => workspace.Tabs.Count == 0))
        {
            throw new SyncException(SyncSessionMessages.InvalidSession);
        }

        if (!TreesAreValid(payload))
        {
            throw new SyncException(SyncSessionMessages.InvalidSession);
        }

        if (!IsWithinLimits(payload))
        {
            throw new SyncException(SyncSessionMessages.TooLargeSession);
        }

        if (!IdsAreValid(payload) || !ReferencesResolve(payload) || !NamesAreValid(payload))
        {
            throw new SyncException(SyncSessionMessages.InvalidSession);
        }
    }

    public static bool IsWithinLimits(SyncSessionPayloadModel payload)
    {
        var tabs = payload.Workspaces.SelectMany(workspace => workspace.Tabs).ToList();
        var panes = tabs.Select(tab => PanesOf(tab.Tree).ToList()).ToList();
        return payload.Workspaces.Count <= SyncSessionLimits.MaxWorkspaces
            && payload.Groups.Count <= SyncSessionLimits.MaxWorkspaces
            && tabs.Count <= SyncSessionLimits.MaxTabs
            && panes.All(tabPanes => tabPanes.Count <= SyncSessionLimits.MaxPanesPerTab)
            && panes.Sum(tabPanes => tabPanes.Count) <= SyncSessionLimits.MaxPanes
            && panes.Sum(tabPanes => tabPanes.Count(pane => pane.Browser)) <= SyncSessionLimits.MaxBrowserPanes;
    }

    public static IEnumerable<SyncPanePayloadModel> PanesOf(SyncNodePayloadModel? node)
    {
        if (node is null)
        {
            yield break;
        }

        if (node.Pane is { } pane)
        {
            yield return pane;
            yield break;
        }

        foreach (var child in PanesOf(node.A).Concat(PanesOf(node.B)))
        {
            yield return child;
        }
    }

    private static bool TreesAreValid(SyncSessionPayloadModel payload)
    {
        var nodes = 0;
        foreach (var tab in payload.Workspaces.SelectMany(workspace => workspace.Tabs))
        {
            if (!IsValidNode(tab.Tree, 0, ref nodes))
            {
                return false;
            }
        }

        return true;
    }

    private static bool IsValidNode(SyncNodePayloadModel? node, int depth, ref int nodes)
    {
        if (node is null || ++nodes > SyncSessionLimits.MaxNodes || depth > SyncSessionLimits.MaxDepth)
        {
            return false;
        }

        if (node.Pane is not null)
        {
            return node is { Axis: null, Ratio: null, A: null, B: null };
        }

        if (!Axes.Contains(node.Axis, StringComparer.Ordinal) || node.Ratio is not (>= SessionLimits.MinRatio and <= SessionLimits.MaxRatio))
        {
            return false;
        }

        return IsValidNode(node.A, depth + 1, ref nodes) && IsValidNode(node.B, depth + 1, ref nodes);
    }

    private static bool IdsAreValid(SyncSessionPayloadModel payload)
    {
        var tabs = payload.Workspaces.SelectMany(workspace => workspace.Tabs).ToList();
        var ids = payload.Groups.Select(group => group.Id)
            .Concat(payload.Workspaces.Select(workspace => workspace.Id))
            .Concat(tabs.Select(tab => tab.Id))
            .Concat(tabs.SelectMany(tab => PanesOf(tab.Tree)).Select(pane => pane.Id))
            .ToList();
        return ids.All(SessionIds.IsValid) && ids.Distinct(StringComparer.OrdinalIgnoreCase).Count() == ids.Count;
    }

    private static bool ReferencesResolve(SyncSessionPayloadModel payload)
    {
        var groups = payload.Groups.Select(group => group.Id).ToHashSet(StringComparer.Ordinal);
        return payload.Workspaces.Any(workspace => workspace.Id == payload.Active)
            && payload.Workspaces.All(workspace =>
                (workspace.Group is null || groups.Contains(workspace.Group))
                && workspace.Tabs.Any(tab => tab.Id == workspace.Active)
                && workspace.Tabs.All(tab => PanesOf(tab.Tree).Any(pane => pane.Id == tab.Active)));
    }

    private static bool NamesAreValid(SyncSessionPayloadModel payload) =>
        payload.Groups.All(group => IsValidItem(group.Name, group.Color))
        && payload.Workspaces.All(workspace => IsValidItem(workspace.Name, workspace.Color) && workspace.Tabs.All(tab => IsValidItem(tab.Name, tab.Color)));

    private static bool IsValidItem(string name, string? color) =>
        SessionNames.IsValid(name) && (color is null || HexColor.Normalize(color) == color);
}
