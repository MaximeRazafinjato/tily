namespace Tily.Core.ClaudeStream;

public static class ClaudeChatProfiles
{
    public const string Planner = "planner";
    public const string Reviewer = "reviewer";
    public const string Trial = "trial";
    public const string Mode = "default";

    public static readonly IReadOnlyList<string> PlannerTools = ["Read", "Grep", "Glob", "Bash(git log:*)", "Bash(git ls-files:*)", "mcp__tily__tily_lot_propose"];
    public static readonly IReadOnlyList<string> ReviewerTools = ["Read", "Grep", "Glob", "Bash(git diff:*)", "Bash(git log:*)", "Bash(git show:*)", "mcp__tily__tily_review_suggest"];

    public static bool IsKnown(string? profile) => profile is Planner or Reviewer or Trial;

    public static IReadOnlyList<string> AllowedTools(string? profile) => profile switch
    {
        Planner => PlannerTools,
        Reviewer => ReviewerTools,
        Trial => [],
        _ => throw new InvalidOperationException($"Profil de conversation inconnu : {profile}")
    };
}
