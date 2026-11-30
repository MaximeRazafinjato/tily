using Tily.Core.Appearance;

namespace Tily.Core.Season;

public static class SeasonCalendar
{
    public const string EventId = "noel";
    public const int AdventDoors = 24;
    public const int December = 12;
    public const int ChristmasEveDay = 24;
    private const int ChristmasDay = 25;
    private const int LastJanuaryDay = 6;

    public static bool InAutoWindow(DateOnly day) => day.Month == December || (day.Month == 1 && day.Day <= LastJanuaryDay);

    public static bool IsActive(SeasonMode mode, DateOnly day) => mode switch
    {
        SeasonMode.Always => true,
        SeasonMode.Never => false,
        _ => InAutoWindow(day)
    };

    public static bool IsActive(SeasonMode mode, DateTime now) => IsActive(mode, DateOnly.FromDateTime(now));

    public static int EventYear(DateOnly day) => day.Month == 1 ? day.Year - 1 : day.Year;

    public static int EventYear(DateTime moment) => EventYear(DateOnly.FromDateTime(moment));

    public static string EventName(int year) => $"Noël {year}";

    public static int? DaysUntilChristmas(DateOnly day)
    {
        var remaining = new DateOnly(EventYear(day), December, ChristmasDay).DayNumber - day.DayNumber;
        return remaining >= 0 ? remaining : null;
    }

    public static int AdventDay(DateOnly day) => day.Month == 1 ? AdventDoors : Math.Min(day.Day, AdventDoors);

    public static DateOnly ChristmasEve(int year) => new(year, December, ChristmasEveDay);
}
