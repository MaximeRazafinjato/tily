using Tily.Core.Agents;
using Tily.Core.Stats;
using Xunit;

namespace Tily.Core.Tests.Stats;

public sealed class AgentStatsObserverTests
{
    private static readonly DateTime First = new(2026, 11, 29, 10, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void Observe_WhenAgentFinishes_ThenTurnCounted()
    {
        var observer = new AgentStatsObserver();
        observer.Observe([Agent(AgentState.Working)]);

        var observation = observer.Observe([Agent(AgentState.Done)]);

        Assert.Equal([StatKind.AgentTurns], observation.Increments);
    }

    [Fact]
    public void Observe_WhenAgentInterrupted_ThenTurnNotCounted()
    {
        var observer = new AgentStatsObserver();
        observer.Observe([Agent(AgentState.Working)]);

        var observation = observer.Observe([Agent(AgentState.Done) with { Interrupted = true }]);

        Assert.Empty(observation.Increments);
    }

    [Fact]
    public void Observe_WhenAgentFirstSeenDone_ThenTurnNotCounted()
    {
        var observation = new AgentStatsObserver().Observe([Agent(AgentState.Done)]);

        Assert.Empty(observation.Increments);
    }

    [Fact]
    public void Observe_WhenWaitingAgentResumes_ThenAnswerCounted()
    {
        var observer = new AgentStatsObserver();
        observer.Observe([Agent(AgentState.Waiting)]);

        var observation = observer.Observe([Agent(AgentState.Working)]);

        Assert.Equal([StatKind.QuestionsAnswered], observation.Increments);
    }

    [Fact]
    public void Observe_WhenSameToolReportedAgain_ThenEachReportCounted()
    {
        var observer = new AgentStatsObserver();
        observer.Observe([Agent(AgentState.Working, "Bash", First)]);

        var observation = observer.Observe([Agent(AgentState.Working, "Bash", First.AddSeconds(2))]);

        Assert.Equal([StatKind.ToolUses, StatKind.BashUses], observation.Increments);
    }

    [Fact]
    public void Observe_WhenReportUnchanged_ThenToolNotCountedTwice()
    {
        var observer = new AgentStatsObserver();
        observer.Observe([Agent(AgentState.Working, "Read", First)]);

        var observation = observer.Observe([Agent(AgentState.Working, "Read", First)]);

        Assert.Empty(observation.Increments);
    }

    [Fact]
    public void Observe_WhenSubagentChangesTool_ThenToolCounted()
    {
        var observer = new AgentStatsObserver();
        observer.Observe([Agent(AgentState.Working) with { Subagents = [new SubagentModel("agent-1", "Explore", "Read")] }]);

        var observation = observer.Observe([Agent(AgentState.Working) with { Subagents = [new SubagentModel("agent-1", "Explore", "Grep")] }]);

        Assert.Equal([StatKind.ToolUses, StatKind.SearchUses], observation.Increments);
    }

    [Fact]
    public void Observe_WhenSeveralAgentsWork_ThenPeaksReported()
    {
        var observation = new AgentStatsObserver().Observe(
        [
            Agent(AgentState.Working) with { ContextTokens = 120_000 },
            Agent(AgentState.Working, paneId: "pane-b") with { ContextTokens = 80_000, SessionId = "session-b" },
            Agent(AgentState.Waiting, paneId: "pane-c")
        ]);

        Assert.Equal((120_000L, 2), (observation.ContextPeak, observation.Working));
    }

    private static PaneAgentModel Agent(AgentState state, string? tool = null, DateTime? reportedAt = null, string paneId = "pane-a") =>
        new(paneId, "claude", state, null) { Tool = tool, ReportedAtUtc = reportedAt ?? First, SessionId = "session-a" };
}
