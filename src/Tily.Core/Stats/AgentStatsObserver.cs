using Tily.Core.Agents;

namespace Tily.Core.Stats;

public sealed record AgentObservationModel(IReadOnlyList<StatKind> Increments, IReadOnlyList<string> Sessions, IReadOnlyList<string> Subagents, long ContextPeak, int Working, int Errors = 0);

public sealed class AgentStatsObserver
{
    private static readonly Dictionary<string, StatKind> ToolFamilies = new(StringComparer.Ordinal)
    {
        ["Bash"] = StatKind.BashUses,
        ["PowerShell"] = StatKind.BashUses,
        ["Read"] = StatKind.ReadUses,
        ["Edit"] = StatKind.EditUses,
        ["MultiEdit"] = StatKind.EditUses,
        ["Write"] = StatKind.EditUses,
        ["NotebookEdit"] = StatKind.EditUses,
        ["Grep"] = StatKind.SearchUses,
        ["Glob"] = StatKind.SearchUses,
        ["WebSearch"] = StatKind.SearchUses,
        ["WebFetch"] = StatKind.SearchUses
    };

    private Dictionary<string, PaneSnapshot> _previous = new(StringComparer.Ordinal);

    public AgentObservationModel Observe(IReadOnlyList<PaneAgentModel> agents)
    {
        var increments = new List<StatKind>();
        var current = new Dictionary<string, PaneSnapshot>(StringComparer.Ordinal);
        var errors = 0;
        foreach (var agent in agents)
        {
            var previous = _previous.GetValueOrDefault(agent.PaneId);
            if (previous is not null && previous.State != AgentState.Error && agent.State == AgentState.Error)
            {
                errors++;
            }

            increments.AddRange(TransitionsOf(previous, agent));
            if (agent.State == AgentState.Working && agent.Tool is { } tool && (previous is null || previous.ReportedAtUtc != agent.ReportedAtUtc || previous.Tool != tool))
            {
                increments.AddRange(ToolUse(tool));
            }

            var subagentTools = new Dictionary<string, string?>(StringComparer.Ordinal);
            foreach (var subagent in agent.Subagents ?? [])
            {
                subagentTools[subagent.Id] = subagent.Tool;
                if (subagent.Tool is { } subagentTool && (previous is null || !previous.SubagentTools.TryGetValue(subagent.Id, out var before) || before != subagentTool))
                {
                    increments.AddRange(ToolUse(subagentTool));
                }
            }

            current[agent.PaneId] = new PaneSnapshot(agent.State, agent.ReportedAtUtc, agent.Tool, subagentTools);
        }

        _previous = current;
        return new AgentObservationModel(
            increments,
            agents.Select(agent => agent.SessionId).OfType<string>().ToList(),
            agents.SelectMany(agent => agent.Subagents ?? []).Select(subagent => subagent.Id).ToList(),
            agents.Select(agent => (long)(agent.ContextTokens ?? 0)).DefaultIfEmpty(0).Max(),
            agents.Count(agent => agent.State == AgentState.Working),
            errors);
    }

    private static IEnumerable<StatKind> TransitionsOf(PaneSnapshot? previous, PaneAgentModel agent)
    {
        if (previous is null)
        {
            yield break;
        }

        if (previous.State != AgentState.Done && agent.State == AgentState.Done && !agent.Interrupted)
        {
            yield return StatKind.AgentTurns;
        }

        if (previous.State == AgentState.Waiting && agent.State == AgentState.Working)
        {
            yield return StatKind.QuestionsAnswered;
        }
    }

    private static IEnumerable<StatKind> ToolUse(string tool)
    {
        yield return StatKind.ToolUses;
        if (ToolFamilies.TryGetValue(tool, out var family))
        {
            yield return family;
        }
    }

    private sealed record PaneSnapshot(AgentState State, DateTime? ReportedAtUtc, string? Tool, IReadOnlyDictionary<string, string?> SubagentTools);
}
