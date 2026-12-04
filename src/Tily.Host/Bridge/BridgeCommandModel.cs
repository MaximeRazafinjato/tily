using System.Text.Json;
using Tily.Core.Appearance;
using Tily.Core.Forge;
using Tily.Core.Git;
using Tily.Core.Review;
using Tily.Core.Settings;
using Tily.Core.Stats;
using Tily.Core.Team;

namespace Tily.Host.Bridge;

public sealed class BridgeCommandModel
{
    public required string Type { get; init; }
    public string? Id { get; init; }
    public string? Error { get; init; }
    public string? Pane { get; init; }
    public string? Data { get; init; }
    public string? Shell { get; init; }
    public string? Cwd { get; init; }
    public string? Path { get; init; }
    public string? Target { get; init; }
    public string? Url { get; init; }
    public string? Href { get; init; }
    public string? Field { get; init; }
    public string? Title { get; init; }
    public string? Body { get; init; }
    public string? Name { get; init; }
    public string? Kind { get; init; }
    public string? Parent { get; init; }
    public string? File { get; init; }
    public string? OldFile { get; init; }
    public string? Message { get; init; }
    public string? Level { get; init; }
    public string? Commit { get; init; }
    public string? Reference { get; init; }
    public string? NewName { get; init; }
    public string? Mode { get; init; }
    public string? Scope { get; init; }
    public string? Source { get; init; }
    public string? Repository { get; init; }
    public string? Project { get; init; }
    public string? Branch { get; init; }
    public string? Base { get; init; }
    public string? Folder { get; init; }
    public string? Command { get; init; }
    public string? ClaudePrompt { get; init; }
    public string? Fingerprint { get; init; }
    public string? Content { get; init; }
    public string? Color { get; init; }
    public string? Version { get; init; }
    public string? Window { get; init; }
    public string? Workspace { get; init; }
    public string[]? Panes { get; init; }
    public string[]? Ids { get; init; }
    public string[]? Keep { get; init; }
    public string[]? Paths { get; init; }
    public string[]? Files { get; init; }
    public string[]? Branches { get; init; }
    public string[]? RemoteBranches { get; init; }
    public string[]? Tags { get; init; }
    public string[]? Stashes { get; init; }
    public string[]? Tabs { get; init; }
    public GitHunkSelectionModel[]? Selection { get; init; }
    public MergeRequestInputModel? MergeRequest { get; init; }
    public MergeRequestInputModel? Original { get; init; }
    public ReviewMergeRequestModel? ReviewTarget { get; init; }
    public ForgeReviewRequestModel? ForgeReview { get; init; }
    public TeamConfigModel? Team { get; init; }
    public CompanionOutfitModel? Outfit { get; init; }
    public FeatureFlagsModel? Flags { get; init; }
    public StatKind? Stat { get; init; }
    public string? Achievement { get; init; }
    public string? Pass { get; init; }
    public int Day { get; init; }
    public int Cols { get; init; }
    public int Rows { get; init; }
    public int Line { get; init; }
    public int EndLine { get; init; }
    public int Column { get; init; }
    public string? Alternative { get; init; }
    public int AlternativeLine { get; init; }
    public int AlternativeColumn { get; init; }
    public int Chars { get; init; }
    public int Count { get; init; }
    public int FontSize { get; init; }
    public bool Enabled { get; init; }
    public int Index { get; init; }
    public int Request { get; init; }
    public int Number { get; init; }
    public bool Amend { get; init; }
    public bool Merged { get; init; }
    public bool Push { get; init; }
    public bool Close { get; init; }
    public bool Force { get; init; }
    public bool Pop { get; init; }
    public bool Checkout { get; init; }
    public bool Untracked { get; init; }
    public bool Confirmed { get; init; }
    public bool RememberFolder { get; init; }
    public bool Install { get; init; }
    public bool Claude { get; init; }
    public bool Database { get; init; }
    public bool Remember { get; init; }
    public bool KeepBranch { get; init; }
    public bool DropDatabase { get; init; }
    public bool AtCursor { get; init; }
    public bool Single { get; init; }
    public string? Pattern { get; init; }
    public bool MatchCase { get; init; }
    public bool WholeWord { get; init; }
    public bool Regex { get; init; }
    public bool AllWorktrees { get; init; }
    public JsonElement? Session { get; init; }
    public JsonElement? Text { get; init; }
    public JsonElement? Settings { get; init; }
    public JsonElement? Notifications { get; init; }
    public JsonElement? Result { get; init; }
    public JsonElement? Payload { get; init; }
    public JsonElement? Drop { get; init; }
    public JsonElement? Workspaces { get; init; }
}
