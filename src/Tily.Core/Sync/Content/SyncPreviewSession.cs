using Tily.Core.Session;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync.Content;

internal static class SyncPreviewSession
{
    public const int MaxItems = 200;

    public static SyncPreviewSessionModel Of(SessionModel? local, SyncSessionImportModel import, IReadOnlyCollection<string> runningPanes, int detachedWindows)
    {
        var before = local ?? new SessionModel();
        var after = import.Session;
        var renames = new List<SyncPreviewRenameModel>();
        var added = new List<string>();
        var removed = new List<string>();
        Compare(before.Groups, after.Groups, group => group.Name, SyncSessionItemKind.Group, renames, added, removed);
        Compare(before.Workspaces, after.Workspaces, workspace => workspace.Name, SyncSessionItemKind.Workspace, renames, added, removed);
        for (var index = 0; index < Math.Min(before.Workspaces.Count, after.Workspaces.Count); index++)
        {
            var prefix = Name(after.Workspaces[index].Name) + " / ";
            Compare(before.Workspaces[index].Tabs, after.Workspaces[index].Tabs, tab => tab.Name, SyncSessionItemKind.Tab, renames, added, removed, prefix);
        }

        return Summary(before, import, renames, added, removed, [], runningPanes, detachedWindows);
    }

    public static SyncPreviewSessionModel OfMerge(SessionModel local, SyncSessionMergeModel merge, IReadOnlyCollection<string> runningPanes, int detachedWindows) =>
        Summary(local, merge.Import, [], merge.Added.Select(Name).ToList(), [], merge.Replaced.Select(Name).ToList(), runningPanes, detachedWindows);

    public static string Name(string name) => SyncVisibleText.Of(SessionNames.Clean(name), SessionNames.MaxLength);

    public static IEnumerable<PaneModel> PanesOf(SessionModel session) => TabsOf(session).SelectMany(tab => SplitTree.Panes(tab.Tree));

    private static SyncPreviewSessionModel Summary(
        SessionModel before,
        SyncSessionImportModel import,
        List<SyncPreviewRenameModel> renames,
        List<string> added,
        List<string> removed,
        List<string> replaced,
        IReadOnlyCollection<string> runningPanes,
        int detachedWindows)
    {
        var after = import.Session;
        var kept = SyncQuarantineModel.IdsOf(after);
        return new SyncPreviewSessionModel(
            Count(before, after, session => session.Workspaces.Count),
            Count(before, after, session => TabsOf(session).Count()),
            Count(before, after, session => PanesOf(session).Count()),
            Count(before, after, session => PanesOf(session).Count(pane => pane.Kind == SessionLimits.BrowserPaneKind)),
            renames.Take(MaxItems).ToList(),
            added.Take(MaxItems).ToList(),
            removed.Take(MaxItems).ToList(),
            replaced.Take(MaxItems).ToList(),
            import.RewrittenPaths,
            PanesOf(before).Select(pane => pane.Id).Where(paneId => !kept.Contains(paneId)).ToList(),
            runningPanes.Count(paneId => !kept.Contains(paneId)),
            import.NotesKept,
            detachedWindows);
    }

    private static IEnumerable<TabModel> TabsOf(SessionModel session) => session.Workspaces.SelectMany(workspace => workspace.Tabs);

    private static SyncPreviewCountModel Count(SessionModel before, SessionModel after, Func<SessionModel, int> count) => new(count(before), count(after));

    private static void Compare<T>(IReadOnlyList<T> before, IReadOnlyList<T> after, Func<T, string> nameOf, SyncSessionItemKind kind, List<SyncPreviewRenameModel> renames, List<string> added, List<string> removed, string prefix = "")
    {
        for (var index = 0; index < Math.Min(before.Count, after.Count); index++)
        {
            var previous = Name(nameOf(before[index]));
            var next = Name(nameOf(after[index]));
            if (previous != next)
            {
                renames.Add(new SyncPreviewRenameModel(kind, previous, next));
            }
        }

        added.AddRange(after.Skip(before.Count).Select(item => prefix + Name(nameOf(item))));
        removed.AddRange(before.Skip(after.Count).Select(item => prefix + Name(nameOf(item))));
    }
}
