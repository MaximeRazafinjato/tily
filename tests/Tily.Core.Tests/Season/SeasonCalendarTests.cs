using Tily.Core.Season;
using Xunit;

namespace Tily.Core.Tests.Season;

public sealed class SeasonCalendarTests
{
    [Theory]
    [InlineData(2026, 11, 29, 12, false)]
    [InlineData(2026, 11, 30, 0, true)]
    [InlineData(2026, 12, 31, 23, true)]
    [InlineData(2027, 1, 1, 0, true)]
    [InlineData(2027, 1, 1, 1, false)]
    [InlineData(2027, 7, 14, 12, false)]
    public void IsActive_WhenEnabled_ThenFollowsNovemberThirtiethToNewYear(int year, int month, int day, int hour, bool expected)
    {
        var now = new DateTime(year, month, day, hour, 5, 0);

        var active = SeasonCalendar.IsActive(true, now);

        Assert.Equal(expected, active);
    }

    [Fact]
    public void IsActive_WhenDisabled_ThenInactiveInDecember()
    {
        var active = SeasonCalendar.IsActive(false, new DateTime(2026, 12, 15, 12, 0, 0));

        Assert.False(active);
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
    [InlineData(2026, 11, 30, 0)]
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
