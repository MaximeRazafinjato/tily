using System.Text.Json.Serialization;

namespace Tily.Core.Session;

public sealed class SessionModel
{
    public int Version { get; set; } = SessionLimits.CurrentVersion;
    public List<WorkspaceModel> Workspaces { get; set; } = new();
    public List<WorkspaceGroupModel> Groups { get; set; } = new();
    public string Active { get; set; } = string.Empty;
    public int Sidebar { get; set; } = SessionLimits.DefaultSidebarWidth;
    public bool SidebarCollapsed { get; set; }
    public string? Screen { get; set; }
    public int ExplorerWidth { get; set; } = SessionLimits.DefaultExplorerWidth;
    public GitGraphLayoutModel? GitGraph { get; set; }
    public List<ClosedTabModel> Closed { get; set; } = new();
    public List<string> Favorites { get; set; } = new();
    public List<QueuedTaskModel> TaskQueue { get; set; } = new();
    public List<BatchModel> Batches { get; set; } = new();
    public List<DoneTaskModel> DoneTasks { get; set; } = new();
}

public sealed class BatchModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Need { get; set; } = string.Empty;
    public string Repository { get; set; } = string.Empty;
    public string Project { get; set; } = string.Empty;
    public string? Planner { get; set; }
    public List<BatchTaskModel> Tasks { get; set; } = new();
    public BatchTrialStateModel? Trial { get; set; }
    public bool AutoContinue { get; set; }
    public string? Autonomy { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class BatchTrialStateModel
{
    public string Path { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string Base { get; set; } = string.Empty;
    public string? Workspace { get; set; }
    public DateTime? RanAtUtc { get; set; }
    public List<BatchTrialResultModel> Results { get; set; } = new();
}

public sealed class BatchTrialResultModel
{
    public string Branch { get; set; } = string.Empty;
    public string Outcome { get; set; } = string.Empty;
    public List<string> Files { get; set; } = new();
    public string? Message { get; set; }
}

public sealed class BatchTaskModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Brief { get; set; } = string.Empty;
    public List<string> After { get; set; } = new();
    public List<string> Zones { get; set; } = new();
    public bool Started { get; set; }
    public string? Branch { get; set; }
}

public sealed class QueuedTaskModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Brief { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string Repository { get; set; } = string.Empty;
    public string Project { get; set; } = string.Empty;
    public string Base { get; set; } = string.Empty;
    public bool PlanFirst { get; set; }
    public bool Install { get; set; }
    public bool Database { get; set; }
    public int? Issue { get; set; }
    public string? Error { get; set; }
    public string? Group { get; set; }
    public string? Autonomy { get; set; }
    public DateTime QueuedAtUtc { get; set; }
}

public sealed class GitGraphLayoutModel
{
    public int ReferencesWidth { get; set; } = SessionLimits.DefaultGitReferencesWidth;
    public bool ReferencesOpen { get; set; } = true;
    public int LabelsWidth { get; set; } = SessionLimits.DefaultGitLabelsWidth;
    public int GraphWidth { get; set; } = SessionLimits.DefaultGitGraphWidth;
    public int AuthorWidth { get; set; } = SessionLimits.DefaultGitAuthorWidth;
    public int DateWidth { get; set; } = SessionLimits.DefaultGitDateWidth;
    public bool AuthorShown { get; set; } = true;
    public bool DateShown { get; set; } = true;
}

public sealed class ClosedTabModel
{
    public string WorkspaceId { get; set; } = string.Empty;
    public string WorkspaceName { get; set; } = string.Empty;
    public int Index { get; set; }
    public TabModel Tab { get; set; } = new();
    public Dictionary<string, string>? Text { get; set; }
    public string? WorkspaceNote { get; set; }
    public string? WorkspaceGroup { get; set; }
}

public sealed class WorkspaceGroupModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool Collapsed { get; set; }
    public string? Note { get; set; }
    public string? Color { get; set; }
}

public sealed class WorkspaceModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public List<TabModel> Tabs { get; set; } = new();
    public string Active { get; set; } = string.Empty;
    public bool? Expanded { get; set; }
    public string? Note { get; set; }
    public string? Color { get; set; }
    public string? Group { get; set; }
    public TaskModel? Task { get; set; }
    public MissionModel? Mission { get; set; }
}

public sealed class MissionModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Objective { get; set; } = string.Empty;
    public string Kind { get; set; } = string.Empty;
    public string Autonomy { get; set; } = string.Empty;
    public string Folder { get; set; } = string.Empty;
    public DateTime CreatedAtUtc { get; set; }
    public DateTime? DoneAtUtc { get; set; }
    public string? Summary { get; set; }
    public MissionRecurrenceModel? Recurrence { get; set; }
    public DateTime? LastRunUtc { get; set; }
}

public sealed class MissionRecurrenceModel
{
    public string Every { get; set; } = string.Empty;
    public string? At { get; set; }
    public int? Day { get; set; }
}

public sealed class TaskModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Brief { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string Repository { get; set; } = string.Empty;
    public string? Worktree { get; set; }
    public bool PlanFirst { get; set; }
    public int? Issue { get; set; }
    public List<TaskCaptureModel> Captures { get; set; } = [];
    public List<TaskStepModel> Steps { get; set; } = [];
    public string? Conversation { get; set; }
    public string? ChatPane { get; set; }
    public string? ChatMode { get; set; }
    public DateTime CreatedAtUtc { get; set; }
}

public sealed class DoneTaskModel
{
    public string Id { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string Brief { get; set; } = string.Empty;
    public string Branch { get; set; } = string.Empty;
    public string Repository { get; set; } = string.Empty;
    public int? Issue { get; set; }
    public string? MergeRequest { get; set; }
    public string? MergeRequestUrl { get; set; }
    public bool Merged { get; set; }
    public string? Conversation { get; set; }
    public int Steps { get; set; }
    public int StepsDone { get; set; }
    public DateTime CreatedAtUtc { get; set; }
    public DateTime FinishedAtUtc { get; set; }
}

public sealed class TaskStepModel
{
    public string Text { get; set; } = string.Empty;
    public bool Done { get; set; }
}

public sealed class TaskCaptureModel
{
    public string File { get; set; } = string.Empty;
    public string Source { get; set; } = string.Empty;
    public DateTime AtUtc { get; set; }
}

public sealed class TabModel
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public bool Manual { get; set; }
    public string Active { get; set; } = string.Empty;
    public bool Explorer { get; set; }
    public string? Panel { get; set; }
    public string? Owner { get; set; }
    public string? Color { get; set; }
    public SplitNodeModel Tree { get; set; } = new();
}

public sealed class SplitNodeModel
{
    public PaneModel? Pane { get; set; }
    public string? Axis { get; set; }
    public double? Ratio { get; set; }
    public SplitNodeModel? A { get; set; }
    public SplitNodeModel? B { get; set; }

    [JsonIgnore]
    public bool IsLeaf => Pane is not null;
}

public sealed class PaneModel
{
    public string Id { get; set; } = string.Empty;
    public string Path { get; set; } = string.Empty;
    public string Shell { get; set; } = string.Empty;
    public string? Owner { get; set; }
    public string? Kind { get; set; }
    public string? Url { get; set; }
    public string? Viewport { get; set; }
    public string? Label { get; set; }
    public string? ClaudeSession { get; set; }
    public string? Chat { get; set; }
}

public static class SessionLimits
{
    public const int MaxPaneLabelChars = 120;
    public const int MaxMissionObjectiveChars = 20000;
    public const int CurrentVersion = 2;
    public const int MaxTaskTitleChars = 200;
    public const int MaxTaskBriefChars = 20000;
    public const int MaxQueuedTasks = 20;
    public const int MaxBatches = 10;
    public const int MaxDoneTasks = 50;
    public const int MaxReferenceChars = 40;
    public const int MaxBatchTasks = 12;
    public const int MaxZones = 10;
    public const int MaxZoneChars = 60;
    public const int MaxTrialFiles = 20;
    public const int MaxTrialMessageChars = 300;
    public const int MaxQueuedErrorChars = 500;
    public const int MaxDepth = 30;
    public const int MaxNodes = 1000;
    public const double MinRatio = 0.1;
    public const double MaxRatio = 0.9;
    public const int MinSidebarWidth = 220;
    public const int MaxSidebarWidth = 450;
    public const int DefaultSidebarWidth = 292;
    public const int MinExplorerWidth = 200;
    public const int MaxExplorerWidth = 600;
    public const int DefaultExplorerWidth = 280;
    public const int MinGitReferencesWidth = 160;
    public const int MaxGitReferencesWidth = 420;
    public const int DefaultGitReferencesWidth = 200;
    public const int MinGitColumnWidth = 48;
    public const int MaxGitColumnWidth = 480;
    public const int DefaultGitLabelsWidth = 140;
    public const int DefaultGitGraphWidth = 100;
    public const int DefaultGitAuthorWidth = 130;
    public const int DefaultGitDateWidth = 120;
    public const int MaxClosedTabs = 5;
    public const int MaxClosedTextChars = 2_000_000;
    public const int MaxFavorites = 50;
    public const int MaxFavoriteLength = 100;
    public const int MaxNoteChars = 100_000;
    public const int MaxOwnerLength = 64;
    public const string BrowserPaneKind = "browser";
    public static readonly string[] Panels = ["files", "git", "notes", "task", "search"];
}
