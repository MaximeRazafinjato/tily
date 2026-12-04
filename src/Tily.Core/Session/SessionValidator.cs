using Tily.Core.Appearance;
using Tily.Core.Atelier;
using Tily.Core.Browser;
using Tily.Core.Captures;
using Tily.Core.ClaudeStream;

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

        session.TaskQueue = (session.TaskQueue ?? [])
            .Where(queued => !string.IsNullOrEmpty(queued.Id) && !string.IsNullOrWhiteSpace(queued.Title) && queued.Title.Length <= SessionLimits.MaxTaskTitleChars && queued.Brief is { Length: <= SessionLimits.MaxTaskBriefChars } && !string.IsNullOrWhiteSpace(queued.Branch) && !string.IsNullOrWhiteSpace(queued.Repository))
            .Take(SessionLimits.MaxQueuedTasks)
            .ToList();
        session.TaskQueue.Where(queued => queued.Group?.Length > SessionLimits.MaxQueuedErrorChars).ToList().ForEach(queued => queued.Group = null);
        session.TaskQueue.Where(queued => queued.Autonomy is not null && !KnownAutonomies.Contains(queued.Autonomy)).ToList().ForEach(queued => queued.Autonomy = null);
        session.TaskQueue.Where(queued => queued.Error?.Length > SessionLimits.MaxQueuedErrorChars).ToList().ForEach(queued => queued.Error = queued.Error![..SessionLimits.MaxQueuedErrorChars]);

        session.Batches = (session.Batches ?? [])
            .Where(batch => !string.IsNullOrEmpty(batch.Id) && !string.IsNullOrWhiteSpace(batch.Title) && batch.Title.Length <= SessionLimits.MaxTaskTitleChars && batch.Need is { Length: <= SessionLimits.MaxTaskBriefChars } && !string.IsNullOrWhiteSpace(batch.Repository))
            .Take(SessionLimits.MaxBatches)
            .ToList();
        session.Batches.ForEach(ValidateBatchTasks);
        session.Screen = session.Screen is "atelier" or "missions" ? session.Screen : null;
        session.Batches.Where(batch => batch.Autonomy is not null && !KnownAutonomies.Contains(batch.Autonomy)).ToList().ForEach(batch => batch.Autonomy = null);
        session.DoneTasks = ValidDoneTasks(session.DoneTasks);

        var groupsResult = ValidateGroups(session);
        if (!groupsResult.IsValid)
        {
            return groupsResult;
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
            if (string.IsNullOrEmpty(group.Id) || group.Name is null)
            {
                return ValidationResultModel.Fail("Groupe de workspaces invalide.");
            }

            if (group.Note?.Length > SessionLimits.MaxNoteChars)
            {
                return ValidationResultModel.Fail("Note du groupe trop longue.");
            }

            group.Color = HexColor.Normalize(group.Color);
        }

        if (session.Groups.Select(group => group.Id).Distinct().Count() != session.Groups.Count)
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

            if (string.IsNullOrEmpty(closed.WorkspaceId) || closed.WorkspaceName is null || closed.Index < 0 || (closed.Text is not null && closed.Text.Values.Any(text => text is null || text.Length > SessionLimits.MaxClosedTextChars)) || closed.WorkspaceNote?.Length > SessionLimits.MaxNoteChars)
            {
                return ValidationResultModel.Fail("Onglet fermé invalide.");
            }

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
        if (string.IsNullOrEmpty(workspace.Id) || workspace.Name is null || workspace.Tabs.Count == 0)
        {
            return ValidationResultModel.Fail("Workspace invalide.");
        }

        if (workspace.Note?.Length > SessionLimits.MaxNoteChars)
        {
            return ValidationResultModel.Fail("Note du workspace trop longue.");
        }

        if (workspace.Task is { } task && (string.IsNullOrEmpty(task.Id) || string.IsNullOrWhiteSpace(task.Title) || task.Title.Length > SessionLimits.MaxTaskTitleChars || task.Brief is null || task.Brief.Length > SessionLimits.MaxTaskBriefChars || task.Branch is null || task.Repository is null))
        {
            return ValidationResultModel.Fail("Tâche du workspace invalide.");
        }

        if (workspace.Mission is { } mission && (string.IsNullOrEmpty(mission.Id) || string.IsNullOrWhiteSpace(mission.Title) || mission.Title.Length > SessionLimits.MaxTaskTitleChars || mission.Objective is null || mission.Objective.Length > SessionLimits.MaxMissionObjectiveChars || mission.Summary?.Length > SessionLimits.MaxMissionObjectiveChars || string.IsNullOrWhiteSpace(mission.Folder)))
        {
            return ValidationResultModel.Fail("Mission du workspace invalide.");
        }

        if (workspace.Task is { Issue: <= 0 } withoutIssue)
        {
            withoutIssue.Issue = null;
        }

        if (workspace.Task is { } withCaptures)
        {
            withCaptures.Captures = (withCaptures.Captures ?? [])
                .Where(capture => CaptureFiles.IsName(capture.File) && capture.Source is { Length: <= CaptureFiles.MaxSourceChars })
                .TakeLast(CaptureFiles.MaxPerTask)
                .ToList();
            withCaptures.Steps = (withCaptures.Steps ?? [])
                .Where(step => !string.IsNullOrWhiteSpace(step.Text) && step.Text.Length <= TaskPlan.MaxStepChars)
                .Take(TaskPlan.MaxSteps)
                .ToList();
            withCaptures.Conversation = ConversationOrNull(withCaptures.Conversation);
            withCaptures.ChatPane = withCaptures.ChatPane is { Length: > 0 and <= 64 } chatPane && chatPane.All(char.IsLetterOrDigit) ? chatPane : null;
            withCaptures.ChatMode = withCaptures.ChatMode is "default" or "acceptEdits" or "plan" or "bypassPermissions" ? withCaptures.ChatMode : null;
        }

        if (workspace.Mission is { Recurrence: { } recurrence } && !MissionSchedule.IsValid(recurrence))
        {
            workspace.Mission.Recurrence = null;
        }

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
        if (string.IsNullOrEmpty(tab.Id) || tab.Name is null)
        {
            return ValidationResultModel.Fail("Onglet invalide.");
        }

        if (tab.Panel is not null && !SessionLimits.Panels.Contains(tab.Panel))
        {
            tab.Panel = null;
        }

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
            return string.IsNullOrEmpty(pane.Id) || pane.Path is null || string.IsNullOrEmpty(pane.Shell)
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
        pane.Label = string.IsNullOrWhiteSpace(pane.Label) ? null : pane.Label.Trim()[..Math.Min(pane.Label.Trim().Length, SessionLimits.MaxPaneLabelChars)];
        pane.ClaudeSession = Guid.TryParseExact(pane.ClaudeSession, "D", out _) ? pane.ClaudeSession : null;
        pane.Chat = ClaudeChatProfiles.IsKnown(pane.Chat) ? pane.Chat : null;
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

    private static void ValidateBatchTasks(BatchModel batch)
    {
        batch.Tasks = (batch.Tasks ?? [])
            .Where(task => !string.IsNullOrEmpty(task.Id) && !string.IsNullOrWhiteSpace(task.Title) && task.Title.Length <= SessionLimits.MaxTaskTitleChars && task.Brief is { Length: <= SessionLimits.MaxTaskBriefChars })
            .Take(SessionLimits.MaxBatchTasks)
            .ToList();
        var ids = batch.Tasks.Select(task => task.Id).ToList();
        for (var index = 0; index < batch.Tasks.Count; index++)
        {
            var earlier = ids.Take(index).ToHashSet();
            var task = batch.Tasks[index];
            task.After = (task.After ?? []).Where(earlier.Contains).Distinct().ToList();
            task.Zones = (task.Zones ?? []).Where(zone => !string.IsNullOrWhiteSpace(zone) && zone.Length <= SessionLimits.MaxZoneChars).Take(SessionLimits.MaxZones).ToList();
        }

        batch.Trial = ValidTrial(batch.Trial);
    }

    private static string? ConversationOrNull(string? conversation) => Guid.TryParseExact(conversation, "D", out _) ? conversation : null;

    private static List<DoneTaskModel> ValidDoneTasks(List<DoneTaskModel>? done)
    {
        var kept = (done ?? [])
            .Where(task => !string.IsNullOrEmpty(task.Id) && !string.IsNullOrWhiteSpace(task.Title) && task.Title.Length <= SessionLimits.MaxTaskTitleChars && task.Brief is { Length: <= SessionLimits.MaxTaskBriefChars } && task.Branch is not null && task.Repository is not null)
            .Take(SessionLimits.MaxDoneTasks)
            .ToList();
        foreach (var task in kept)
        {
            task.Conversation = ConversationOrNull(task.Conversation);
            task.Issue = task.Issue > 0 ? task.Issue : null;
            task.MergeRequest = task.MergeRequest?.Length <= SessionLimits.MaxReferenceChars ? task.MergeRequest : null;
            task.MergeRequestUrl = Uri.TryCreate(task.MergeRequestUrl, UriKind.Absolute, out var url) && (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp) ? task.MergeRequestUrl : null;
            task.Steps = Math.Clamp(task.Steps, 0, TaskPlan.MaxSteps);
            task.StepsDone = Math.Clamp(task.StepsDone, 0, task.Steps);
        }

        return kept;
    }

    private static readonly HashSet<string> TrialOutcomes = ["merged", "included", "conflict", "missing", "failed"];
    private static readonly HashSet<string> KnownAutonomies = ["all", "edits", "ask"];

    private static BatchTrialStateModel? ValidTrial(BatchTrialStateModel? trial)
    {
        if (trial is null || string.IsNullOrWhiteSpace(trial.Path) || string.IsNullOrWhiteSpace(trial.Branch) || string.IsNullOrWhiteSpace(trial.Base))
        {
            return null;
        }

        trial.Results = (trial.Results ?? [])
            .Where(result => !string.IsNullOrWhiteSpace(result.Branch) && TrialOutcomes.Contains(result.Outcome))
            .Take(SessionLimits.MaxBatchTasks)
            .ToList();
        foreach (var result in trial.Results)
        {
            result.Files = (result.Files ?? []).Where(file => !string.IsNullOrWhiteSpace(file)).Take(SessionLimits.MaxTrialFiles).ToList();
            result.Message = result.Message?.Length > SessionLimits.MaxTrialMessageChars ? result.Message[..SessionLimits.MaxTrialMessageChars] : result.Message;
        }

        return trial;
    }
}
