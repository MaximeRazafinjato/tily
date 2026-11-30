using Tily.Core.Agents;
using Tily.Core.Appearance;
using Tily.Core.Stats;
using Xunit;

namespace Tily.Core.Tests.Stats;

public sealed class StatsTrackerWinterTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));
    private DateTime _now = new(2026, 12, 10, 14, 0, 0, DateTimeKind.Local);
    private SeasonMode _mode = SeasonMode.Auto;

    public StatsTrackerWinterTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void Add_WhenSeasonalStatOutsideSeason_ThenIgnored()
    {
        _now = new DateTime(2026, 11, 30, 14, 0, 0);
        var tracker = Tracker();

        tracker.Add(StatKind.Snowballs);

        Assert.Equal(0, tracker.Value(StatKind.Snowballs));
    }

    [Fact]
    public void Add_WhenHundredSnowballsInSeason_ThenSnowballFightUnlockedInTheNoelEvent()
    {
        var tracker = Tracker();

        var unlocked = tracker.Add(StatKind.Snowballs, 100);

        Assert.Equal(("snowballFight", "noel", 2026), (unlocked.Single().Id, Event(tracker, "snowballFight").Event, Event(tracker, "snowballFight").EventYear));
    }

    [Fact]
    public void Snapshot_WhenRead_ThenNoelAchievementsKeptOutOfTheRegularList()
    {
        var snapshot = Tracker().Snapshot(true);

        Assert.Equal((11, false), (snapshot.EventAchievements.Count, snapshot.Achievements.Any(achievement => achievement.Id == "fullSack")));
    }

    [Theory]
    [InlineData(20, 1)]
    [InlineData(19, 0)]
    public void Add_WhenCommitOnChristmasEve_ThenCountedOnlyFromEightPm(int hour, long expected)
    {
        _now = new DateTime(2026, 12, 24, hour, 30, 0);
        var tracker = Tracker();

        tracker.Add(StatKind.Commits);

        Assert.Equal(expected, tracker.Value(StatKind.ChristmasEveCommits));
    }

    [Fact]
    public void RecordDay_WhenNoPushFromTwentyFourthToTwentySixth_ThenTruceOnTheTwentySeventh()
    {
        var tracker = Tracker();
        _now = new DateTime(2026, 12, 25, 10, 0, 0);
        tracker.RecordDay();
        _now = new DateTime(2026, 12, 27, 9, 0, 0);

        var unlocked = tracker.RecordDay();

        Assert.Equal("confectionersTruce", unlocked.Single().Id);
    }

    [Fact]
    public void RecordDay_WhenPushOnChristmasDay_ThenNoTruce()
    {
        var tracker = Tracker();
        _now = new DateTime(2026, 12, 25, 10, 0, 0);
        tracker.RecordDay();
        tracker.Add(StatKind.Pushes);
        _now = new DateTime(2026, 12, 27, 9, 0, 0);

        tracker.RecordDay();

        Assert.Equal(0, tracker.Value(StatKind.Truces));
    }

    [Fact]
    public void ObserveAgents_WhenDecemberDayEndsWithoutError_ThenErrorFreeDayCounted()
    {
        var tracker = Tracker();
        FinishTurns(tracker, StatsTracker.WiseDayMinTurns);
        _now = _now.AddDays(1);

        tracker.RecordDay();

        Assert.Equal(1, tracker.Value(StatKind.ErrorFreeDays));
    }

    [Fact]
    public void ObserveAgents_WhenAgentFailedDuringTheDay_ThenNoErrorFreeDay()
    {
        var tracker = Tracker();
        FinishTurns(tracker, StatsTracker.WiseDayMinTurns);
        tracker.ObserveAgents([Agent(AgentState.Error)]);
        _now = _now.AddDays(1);

        tracker.RecordDay();

        Assert.Equal(0, tracker.Value(StatKind.ErrorFreeDays));
    }

    [Fact]
    public void ObserveAgents_WhenFiftySubagentsTheSameDay_ThenSantasWorkshopUnlocked()
    {
        var tracker = Tracker();

        var unlocked = tracker.ObserveAgents([Agent(AgentState.Working) with { Subagents = Enumerable.Range(0, 50).Select(index => new SubagentModel($"lutin-{index}", "Explore")).ToList() }]);

        Assert.Contains("santasWorkshop", unlocked.Select(achievement => achievement.Id));
    }

    [Fact]
    public void ObserveAgents_WhenSubagentsSpreadOverTwoDays_ThenDailyPeakOnly()
    {
        var tracker = Tracker();
        tracker.ObserveAgents([Agent(AgentState.Working) with { Subagents = Subagents("a", 30) }]);
        _now = _now.AddDays(1);

        tracker.ObserveAgents([Agent(AgentState.Working) with { Subagents = Subagents("b", 30) }]);

        Assert.Equal(30, tracker.Value(StatKind.SubagentsInADay));
    }

    [Fact]
    public void ObserveAgents_WhenFiveHundredThousandTokensOutOfSeason_ThenNoSageBeard()
    {
        _now = new DateTime(2026, 11, 20, 14, 0, 0);
        var tracker = Tracker();

        tracker.ObserveAgents([Agent(AgentState.Working) with { ContextTokens = 500_000 }]);

        Assert.Equal(0, tracker.Value(StatKind.SeasonContextPeak));
    }

    [Fact]
    public void RaiseTo_WhenTenSleighGifts_ThenFullSackUnlocked()
    {
        var tracker = Tracker();

        var unlocked = tracker.RaiseTo(StatKind.SleighGifts, 10);

        Assert.Equal("fullSack", unlocked.Single().Id);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private StatsTracker Tracker() => new(new StatsRepository(_directory), () => 0, () => _now, () => _mode);

    private static EventAchievementStateModel Event(StatsTracker tracker, string id) => tracker.Snapshot(true).EventAchievements.Single(achievement => achievement.Id == id);

    private static PaneAgentModel Agent(AgentState state) => new("pane-a", "claude", state, null);

    private static List<SubagentModel> Subagents(string prefix, int count) => Enumerable.Range(0, count).Select(index => new SubagentModel($"{prefix}-{index}", "Explore")).ToList();

    private static void FinishTurns(StatsTracker tracker, int turns)
    {
        for (var turn = 0; turn < turns; turn++)
        {
            tracker.ObserveAgents([Agent(AgentState.Working)]);
            tracker.ObserveAgents([Agent(AgentState.Done)]);
        }
    }
}
