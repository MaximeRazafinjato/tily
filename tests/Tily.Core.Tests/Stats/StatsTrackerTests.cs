using Tily.Core.Agents;
using Tily.Core.Appearance;
using Tily.Core.Session;
using Tily.Core.Stats;
using Xunit;

namespace Tily.Core.Tests.Stats;

public sealed class StatsTrackerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));
    private DateTime _now = new(2026, 11, 29, 14, 0, 0, DateTimeKind.Local);
    private long _shiny;

    public StatsTrackerTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void Add_WhenGoalReached_ThenAchievementUnlockedOnce()
    {
        var tracker = Tracker();

        var first = tracker.Add(StatKind.Throws, 10);
        var second = tracker.Add(StatKind.Throws);

        Assert.Equal(("acrobat", 0), (first.Single().Id, second.Count));
    }

    [Fact]
    public void MarkSeen_WhenAchievementUnlocked_ThenNoLongerUnseen()
    {
        var tracker = Tracker();
        tracker.Add(StatKind.Pets, 10);

        tracker.MarkSeen("cuddle");

        Assert.False(Achievement(tracker, "cuddle").Unseen);
    }

    [Fact]
    public void Add_WhenTrackerReloaded_ThenCountersAndUnlocksKept()
    {
        Tracker().Add(StatKind.Pets, 10);

        var reloaded = Tracker();

        Assert.Equal((10L, true), (reloaded.Value(StatKind.Pets), Achievement(reloaded, "cuddle").UnlockedAt is not null));
    }

    [Fact]
    public void Evaluate_WhenShinyAlreadyEncountered_ThenShootingStarUnlocked()
    {
        _shiny = 1;

        var unlocked = Tracker().Evaluate();

        Assert.Equal(["shootingStar"], unlocked.Select(achievement => achievement.Id).ToList());
    }

    [Fact]
    public void RecordDay_WhenConsecutiveDays_ThenStreakGrows()
    {
        var tracker = Tracker();
        tracker.RecordDay();
        _now = _now.AddDays(1);
        tracker.RecordDay();
        _now = _now.AddDays(1);

        tracker.RecordDay();

        Assert.Equal((3L, 3L), (tracker.Value(StatKind.DaysUsed), tracker.Value(StatKind.BestStreak)));
    }

    [Fact]
    public void RecordDay_WhenDaySkipped_ThenStreakRestartsButBestKept()
    {
        var tracker = Tracker();
        tracker.RecordDay();
        _now = _now.AddDays(1);
        tracker.RecordDay();
        _now = _now.AddDays(2);

        tracker.RecordDay();

        Assert.Equal((3L, 2L), (tracker.Value(StatKind.DaysUsed), tracker.Value(StatKind.BestStreak)));
    }

    [Fact]
    public void RecordMinute_WhenNight_ThenNightMinuteCounted()
    {
        _now = new DateTime(2026, 11, 29, 2, 30, 0, DateTimeKind.Local);
        var tracker = Tracker();

        tracker.RecordMinute();

        Assert.Equal((1L, 1L), (tracker.Value(StatKind.MinutesOpen), tracker.Value(StatKind.NightMinutes)));
    }

    [Fact]
    public void ObserveSession_WhenFirstSession_ThenLayoutSeededWithoutCounting()
    {
        var tracker = Tracker();

        tracker.ObserveSession(Session(("w1", "t1", ["p1", "p2"])));

        Assert.Equal((0L, 0L, 0L), (tracker.Value(StatKind.WorkspacesCreated), tracker.Value(StatKind.TabsCreated), tracker.Value(StatKind.PanesCreated)));
    }

    [Fact]
    public void ObserveSession_WhenTabAndPaneAdded_ThenCreationsCounted()
    {
        var tracker = Tracker();
        tracker.ObserveSession(Session(("w1", "t1", ["p1"])));

        tracker.ObserveSession(Session(("w1", "t1", ["p1", "p2"]), ("w1", "t2", ["p3"])));

        Assert.Equal((0L, 1L, 2L), (tracker.Value(StatKind.WorkspacesCreated), tracker.Value(StatKind.TabsCreated), tracker.Value(StatKind.PanesCreated)));
    }

    [Fact]
    public void ObserveAgents_WhenSameSessionSeenAfterRestart_ThenCountedOnce()
    {
        Tracker().ObserveAgents([new PaneAgentModel("pane-a", "claude", AgentState.Working, null) { SessionId = "session-1" }]);
        var restarted = Tracker();

        restarted.ObserveAgents([new PaneAgentModel("pane-b", "claude", AgentState.Working, null) { SessionId = "session-1" }]);

        Assert.Equal(1L, restarted.Value(StatKind.AgentSessions));
    }

    [Fact]
    public void LockedReason_WhenWearingLockedCosmetic_ThenNamesAchievementInFrench()
    {
        var reason = Tracker().LockedReason(null, new CompanionOutfitModel(Hat: "cowboy"));

        Assert.Equal("Ce cosmétique est verrouillé : débloquez le succès « Gâchette facile » (Faire lancer 100 commandes Bash à vos agents).", reason);
    }

    [Fact]
    public void LockedReason_WhenLockedCosmeticAlreadyWorn_ThenAccepted()
    {
        var worn = new CompanionOutfitModel(Hat: "crown");

        var reason = Tracker().LockedReason(worn, worn with { Face = "mustache" });

        Assert.Null(reason);
    }

    [Fact]
    public void LockedReason_WhenCosmeticUnlocked_ThenAccepted()
    {
        var tracker = Tracker();
        tracker.Add(StatKind.BashUses, 100);

        var reason = tracker.LockedReason(null, new CompanionOutfitModel(Hat: "cowboy"));

        Assert.Null(reason);
    }

    [Fact]
    public void UnlockAll_WhenCalled_ThenEverythingUnlockedWithoutUnseen()
    {
        var tracker = Tracker();

        tracker.UnlockAll();

        Assert.All(tracker.Snapshot(true).Achievements, achievement => Assert.Equal((false, false), (achievement.Locked, achievement.Unseen)));
    }

    [Fact]
    public void Reset_WhenStatsRecorded_ThenCountersAndUnlocksCleared()
    {
        var tracker = Tracker();
        tracker.Add(StatKind.Pets, 10);

        tracker.Reset();

        Assert.Equal((0L, true), (tracker.Value(StatKind.Pets), Achievement(tracker, "cuddle").Locked));
    }

    [Fact]
    public void Snapshot_WhenDisabled_ThenNothingLocked()
    {
        var snapshot = Tracker().Snapshot(false);

        Assert.DoesNotContain(snapshot.Achievements, achievement => achievement.Locked);
    }

    [Fact]
    public void Snapshot_WhenStatExceedsGoal_ThenProgressCappedAtGoal()
    {
        var tracker = Tracker();
        tracker.Add(StatKind.Throws, 25);

        Assert.Equal(10L, Achievement(tracker, "acrobat").Progress);
    }

    [Fact]
    public void Value_WhenStatsFileHasRemovedStat_ThenOtherCountersKept()
    {
        File.WriteAllText(Path.Combine(_directory, StatsRepository.FileName), """{"counters":{"firesideMinutes":42,"pets":7}}""");

        var tracker = Tracker();

        Assert.Equal(7L, tracker.Value(StatKind.Pets));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private StatsTracker Tracker() => new(new StatsRepository(_directory), () => _shiny, () => _now);

    private static AchievementStateModel Achievement(StatsTracker tracker, string id) => tracker.Snapshot(true).Achievements.Single(achievement => achievement.Id == id);

    private static SessionModel Session(params (string Workspace, string Tab, string[] Panes)[] tabs) => new()
    {
        Workspaces = tabs.GroupBy(tab => tab.Workspace).Select(workspace => new WorkspaceModel
        {
            Id = workspace.Key,
            Tabs = workspace.Select(tab => new TabModel { Id = tab.Tab, Tree = Tree(tab.Panes) }).ToList()
        }).ToList()
    };

    private static SplitNodeModel Tree(string[] panes) =>
        panes.Length == 1
            ? new SplitNodeModel { Pane = new PaneModel { Id = panes[0] } }
            : new SplitNodeModel { Axis = "row", A = Tree(panes[..1]), B = Tree(panes[1..]) };
}
