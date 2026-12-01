namespace Tily.Core.Season;

public static class SeasonCalendar
{
    public const string EventId = "noel";
    public const int AdventDoors = 24;
    public const int November = 11;
    public const int December = 12;
    public const int ChristmasEveDay = 24;
    private const int ChristmasDay = 25;
    private const int FirstDay = 30;
    private static readonly TimeSpan NewYearGrace = TimeSpan.FromMinutes(10);

    public static bool InWindow(DateTime now) =>
        (now.Month == November && now.Day >= FirstDay) || now.Month == December || (now.Month == 1 && now.Day == 1 && now.TimeOfDay < NewYearGrace);

    public static bool IsActive(bool enabled, DateTime now) => enabled && InWindow(now);

    public static int EventYear(DateOnly day) => day.Month == 1 ? day.Year - 1 : day.Year;

    public static int EventYear(DateTime moment) => EventYear(DateOnly.FromDateTime(moment));

    public static string EventName(int year) => $"Noël {year}";

    public static int? DaysUntilChristmas(DateOnly day)
    {
        var remaining = new DateOnly(EventYear(day), December, ChristmasDay).DayNumber - day.DayNumber;
        return remaining >= 0 ? remaining : null;
    }

    public static int AdventDay(DateOnly day) => day.Month switch
    {
        1 => AdventDoors,
        December => Math.Min(day.Day, AdventDoors),
        _ => 0
    };

    public static DateOnly ChristmasEve(int year) => new(year, December, ChristmasEveDay);
}
