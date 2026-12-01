using Tily.Core.Season;
using Xunit;

namespace Tily.Core.Tests.Season;

public sealed class SleighPlannerTests
{
    [Fact]
    public void Plan_WhenFirstOfDecember_ThenElevenPassesOnDistinctDays()
    {
        var now = new DateTime(2026, 12, 1, 8, 0, 0);

        var passes = SleighPlanner.Plan(now, new Random(7));

        Assert.Equal((11, 11), (passes.Count, passes.Select(pass => pass.DueAt.Date).Distinct().Count()));
    }

    [Fact]
    public void Plan_WhenRead_ThenDuringWorkingHoursAndNeverOnChristmasEve()
    {
        var now = new DateTime(2026, 12, 1, 8, 0, 0);

        var passes = Enumerable.Range(0, 50).SelectMany(seed => SleighPlanner.Plan(now, new Random(seed))).ToList();

        Assert.All(passes, pass => Assert.True(pass.DueAt.Hour is >= SleighPlanner.FirstHour and < SleighPlanner.LastHour && pass.DueAt.Day != 24, pass.DueAt.ToString("O")));
    }

    [Fact]
    public void Plan_WhenLateInDecember_ThenOnlyRemainingDaysAndNothingPast()
    {
        var now = new DateTime(2026, 12, 27, 15, 30, 0);

        var passes = SleighPlanner.Plan(now, new Random(3));

        Assert.Equal((5, true), (passes.Count, passes.All(pass => pass.DueAt > now)));
    }

    [Fact]
    public void Plan_WhenNotDecember_ThenEmpty()
    {
        var now = new DateTime(2026, 11, 30, 10, 0, 0);

        var passes = SleighPlanner.Plan(now, new Random(1));

        Assert.Empty(passes);
    }

    [Fact]
    public void Reschedule_WhenPassMissedYesterday_ThenMovedToTodayOrFirstFreeDay()
    {
        var now = new DateTime(2026, 12, 10, 11, 0, 0);
        var missed = new SleighPassFileModel { DueAt = new DateTime(2026, 12, 9, 10, 0, 0) };
        var today = new SleighPassFileModel { DueAt = new DateTime(2026, 12, 10, 16, 0, 0) };

        SleighPlanner.Reschedule([missed, today], now, new Random(2));

        Assert.Equal(new DateTime(2026, 12, 11), missed.DueAt.Date);
    }

    [Fact]
    public void Reschedule_WhenTodayIsFreeAndAfterWorkingHours_ThenDueNow()
    {
        var now = new DateTime(2026, 12, 10, 20, 0, 0);
        var missed = new SleighPassFileModel { DueAt = new DateTime(2026, 12, 9, 10, 0, 0) };

        SleighPlanner.Reschedule([missed], now, new Random(2));

        Assert.Equal(now, missed.DueAt);
    }

    [Fact]
    public void Reschedule_WhenNextDayIsChristmasEve_ThenSkipsIt()
    {
        var now = new DateTime(2026, 12, 23, 10, 0, 0);
        var missed = new SleighPassFileModel { DueAt = new DateTime(2026, 12, 22, 10, 0, 0) };
        var today = new SleighPassFileModel { DueAt = new DateTime(2026, 12, 23, 16, 0, 0) };

        SleighPlanner.Reschedule([missed, today], now, new Random(2));

        Assert.Equal(new DateTime(2026, 12, 25), missed.DueAt.Date);
    }
}
