using Tily.Core.Atelier;
using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class MissionScheduleTests
{
    private static MissionRecurrenceModel Every(string every, string? at = null, int? day = null) => new() { Every = every, At = at, Day = day };

    [Fact]
    public void Next_WhenDailyAndTimeNotReachedToday_ThenToday()
    {
        Assert.Equal(new DateTime(2026, 12, 1, 8, 0, 0), MissionSchedule.Next(Every(MissionSchedule.Daily, "08:00"), new DateTime(2026, 12, 1, 7, 30, 0)));
    }

    [Fact]
    public void Next_WhenDailyAndTimePassed_ThenTomorrow()
    {
        Assert.Equal(new DateTime(2026, 12, 2, 8, 0, 0), MissionSchedule.Next(Every(MissionSchedule.Daily, "08:00"), new DateTime(2026, 12, 1, 8, 0, 0)));
    }

    [Fact]
    public void Next_WhenWeeklyOnMonday_ThenNextMonday()
    {
        Assert.Equal(new DateTime(2026, 12, 7, 9, 30, 0), MissionSchedule.Next(Every(MissionSchedule.Weekly, "09:30", (int)DayOfWeek.Monday), new DateTime(2026, 12, 1, 22, 0, 0)));
    }

    [Fact]
    public void Next_WhenHourly_ThenOneHourLater()
    {
        Assert.Equal(new DateTime(2026, 12, 1, 23, 15, 0), MissionSchedule.Next(Every(MissionSchedule.Hourly), new DateTime(2026, 12, 1, 22, 15, 0)));
    }

    [Theory]
    [InlineData("day", "25:00", null)]
    [InlineData("day", null, null)]
    [InlineData("week", "08:00", 7)]
    [InlineData("month", "08:00", null)]
    public void IsValid_WhenMalformed_ThenFalse(string every, string? at, int? day)
    {
        Assert.False(MissionSchedule.IsValid(Every(every, at, day)));
    }

    [Fact]
    public void Due_WhenRunMissedWhileClosed_ThenDueOnceUntilRunRecorded()
    {
        var created = new DateTime(2026, 11, 29, 6, 0, 0, DateTimeKind.Local).ToUniversalTime();
        var session = SessionFactory.Initial();
        session.Workspaces[0].Mission = new MissionModel { Id = "veille", Title = "Veille", Folder = @"C:\Atelier\veille", CreatedAtUtc = created, Recurrence = Every(MissionSchedule.Daily, "08:00") };
        var now = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Local).ToUniversalTime();

        var due = MissionSchedule.Due(session, now);
        session.Workspaces[0].Mission!.LastRunUtc = now;
        var afterRun = MissionSchedule.Due(session, now);

        Assert.Equal(("veille", 0), (string.Join(",", due), afterRun.Count));
    }

    [Fact]
    public void RunPrompt_WhenScheduled_ThenObjectiveAndPreviousResults()
    {
        var prompt = MissionFolders.RunPrompt("Veille", "Trouver les offres .NET.", @"C:\Atelier\veille", MissionKind.Research, new DateTime(2026, 12, 2, 8, 0, 0));

        Assert.True(prompt.Contains("Trouver les offres .NET.") && prompt.Contains("nouvelle exécution") && prompt.Contains("02/12 08:00"));
    }
}
