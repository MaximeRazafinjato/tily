using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

internal static class SyncSessionMerger
{
    public static SyncSessionMergeModel? Merge(SessionModel local, SyncSessionImportModel received)
    {
        var merged = Copy(local);
        var incoming = Copy(received.Session);
        var incomingWorkspaces = incoming.Workspaces.ToLookup(workspace => workspace.Name, StringComparer.Ordinal);
        var incomingGroups = incoming.Groups.ToLookup(group => group.Name, StringComparer.Ordinal);
        var replacedWorkspaces = merged.Workspaces.Where(workspace => incomingWorkspaces.Contains(workspace.Name)).ToList();
        if (replacedWorkspaces.Count == merged.Workspaces.Count)
        {
            return null;
        }

        var replacedGroups = merged.Groups.Where(group => incomingGroups.Contains(group.Name)).ToList();
        var groupSuccessors = replacedGroups.ToDictionary(group => group.Id, group => incomingGroups[group.Name].First().Id, StringComparer.Ordinal);
        var activeId = ActiveOf(merged, incoming, incomingWorkspaces);
        merged.Workspaces = Contiguous(Ordered(merged.Workspaces, incoming.Workspaces, incomingWorkspaces, groupSuccessors));
        merged.Groups = [.. merged.Groups.Except(replacedGroups), .. incoming.Groups];
        merged.Active = activeId;

        var notes = new SyncLocalNotes(merged, received.Applied.Contains(SyncCategory.Notes));
        notes.Keep(new SessionModel { Workspaces = replacedWorkspaces, Groups = replacedGroups });
        RequireWithinLimits(merged);
        if (!SessionValidator.Validate(merged).IsValid)
        {
            throw new SyncException(SyncSessionMessages.MergeInvalid);
        }

        IReadOnlyList<string> warnings = notes.Overflow ? [.. received.Warnings, SyncSessionMessages.NotesTooLong] : received.Warnings;
        var import = received with
        {
            Session = merged,
            Quarantine = received.Quarantine.Within(merged),
            NotesKept = notes.Kept,
            Warnings = warnings
        };
        var replacedNames = replacedGroups.Select(group => group.Name).Concat(replacedWorkspaces.Select(workspace => workspace.Name)).ToList();
        var added = incoming.Groups.Where(group => !replacedGroups.Any(replaced => replaced.Name == group.Name)).Select(group => group.Name)
            .Concat(incoming.Workspaces.Where(workspace => !replacedWorkspaces.Any(replaced => replaced.Name == workspace.Name)).Select(workspace => workspace.Name))
            .ToList();
        return new SyncSessionMergeModel(import, added, replacedNames);
    }

    private static string ActiveOf(SessionModel local, SessionModel incoming, ILookup<string, WorkspaceModel> incomingWorkspaces)
    {
        var active = local.Workspaces.FirstOrDefault(workspace => workspace.Id == local.Active);
        if (active is null)
        {
            return incoming.Active;
        }

        return incomingWorkspaces.Contains(active.Name) ? incomingWorkspaces[active.Name].First().Id : active.Id;
    }

    private static List<WorkspaceModel> Ordered(
        IReadOnlyList<WorkspaceModel> local,
        IReadOnlyList<WorkspaceModel> incoming,
        ILookup<string, WorkspaceModel> incomingWorkspaces,
        IReadOnlyDictionary<string, string> groupSuccessors)
    {
        var ordered = new List<WorkspaceModel>();
        var placed = new HashSet<WorkspaceModel>(ReferenceEqualityComparer.Instance);
        foreach (var workspace in local)
        {
            if (incomingWorkspaces.Contains(workspace.Name))
            {
                Place(incomingWorkspaces[workspace.Name], ordered, placed);
                continue;
            }

            if (workspace.Group is { } group && groupSuccessors.TryGetValue(group, out var successor))
            {
                workspace.Group = successor;
            }

            ordered.Add(workspace);
        }

        Place(incoming, ordered, placed);
        return ordered;
    }

    private static void Place(IEnumerable<WorkspaceModel> workspaces, List<WorkspaceModel> ordered, HashSet<WorkspaceModel> placed)
    {
        foreach (var workspace in workspaces)
        {
            if (placed.Add(workspace))
            {
                ordered.Add(workspace);
            }
        }
    }

    private static List<WorkspaceModel> Contiguous(IReadOnlyList<WorkspaceModel> workspaces)
    {
        var contiguous = new List<WorkspaceModel>();
        var groups = new HashSet<string>(StringComparer.Ordinal);
        foreach (var workspace in workspaces)
        {
            if (workspace.Group is null)
            {
                contiguous.Add(workspace);
            }
            else if (groups.Add(workspace.Group))
            {
                contiguous.AddRange(workspaces.Where(candidate => candidate.Group == workspace.Group));
            }
        }

        return contiguous;
    }

    private static void RequireWithinLimits(SessionModel session)
    {
        var tabs = session.Workspaces.SelectMany(workspace => workspace.Tabs).ToList();
        var panes = tabs.SelectMany(tab => SplitTree.Panes(tab.Tree)).ToList();
        if (session.Workspaces.Count > SyncSessionLimits.MaxWorkspaces
            || tabs.Count > SyncSessionLimits.MaxTabs
            || panes.Count > SyncSessionLimits.MaxPanes
            || panes.Count(pane => pane.Kind == SessionLimits.BrowserPaneKind) > SyncSessionLimits.MaxBrowserPanes
            || tabs.Any(tab => SplitTree.Panes(tab.Tree).Count() > SyncSessionLimits.MaxPanesPerTab))
        {
            throw new SyncException(SyncSessionMessages.MergeTooLarge);
        }
    }

    private static SessionModel Copy(SessionModel session) =>
        JsonSerializer.Deserialize<SessionModel>(JsonSerializer.Serialize(session, SessionRepository.JsonOptions), SessionRepository.JsonOptions)!;
}
