using Tily.Core.Appearance;
using Tily.Core.Season;
using Xunit;

namespace Tily.Core.Tests.Season;

public sealed class SeasonCalendarTests
{
    [Theory]
    [InlineData(2026, 11, 30, false)]
    [InlineData(2026, 12, 1, true)]
    [InlineData(2026, 12, 31, true)]
    [InlineData(2027, 1, 6, true)]
    [InlineData(2027, 1, 7, false)]
    public void IsActive_WhenAuto_ThenFollowsDecemberFirstToJanuarySixth(int year, int month, int day, bool expected)
    {
        var date = new DateOnly(year, month, day);

        var active = SeasonCalendar.IsActive(SeasonMode.Auto, date);

        Assert.Equal(expected, active);
    }

    [Theory]
    [InlineData(SeasonMode.Always, 7, true)]
    [InlineData(SeasonMode.Never, 12, false)]
    public void IsActive_WhenForced_ThenIgnoresDate(SeasonMode mode, int month, bool expected)
    {
        var date = new DateOnly(2026, month, 15);

        var active = SeasonCalendar.IsActive(mode, date);

        Assert.Equal(expected, active);
    }

    [Theory]
    [InlineData(2026, 12, 15, 2026)]
    [InlineData(2027, 1, 3, 2026)]
    public void EventYear_WhenJanuary_ThenPreviousDecember(int year, int month, int day, int expected)
    {
        var date = new DateOnly(year, month, day);

        var eventYear = SeasonCalendar.EventYear(date);

        Assert.Equal(expected, eventYear);
    }

    [Theory]
    [InlineData(12, 13, 12)]
    [InlineData(12, 25, 0)]
    [InlineData(12, 26, null)]
    public void DaysUntilChristmas_WhenRead_ThenCountsDownToTheTwentyFifth(int month, int day, int? expected)
    {
        var date = new DateOnly(2026, month, day);

        var remaining = SeasonCalendar.DaysUntilChristmas(date);

        Assert.Equal(expected, remaining);
    }

    [Theory]
    [InlineData(2026, 12, 3, 3)]
    [InlineData(2026, 12, 28, 24)]
    [InlineData(2027, 1, 2, 24)]
    public void AdventDay_WhenRead_ThenLastOpenableDoor(int year, int month, int day, int expected)
    {
        var date = new DateOnly(year, month, day);

        var door = SeasonCalendar.AdventDay(date);

        Assert.Equal(expected, door);
    }

    [Fact]
    public void EventName_WhenRead_ThenNoelAndYear()
    {
        var name = SeasonCalendar.EventName(2026);

        Assert.Equal("Noël 2026", name);
    }
}
