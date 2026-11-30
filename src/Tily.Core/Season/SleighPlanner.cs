namespace Tily.Core.Season;

public static class SleighPlanner
{
    public const int Passes = 11;
    public const int FirstHour = 9;
    public const int LastHour = 19;
    private const int MinutesPerHour = 60;
    private const int LastDecemberDay = 31;

    public static List<SleighPassFileModel> Plan(DateTime now, Random random)
    {
        var today = DateOnly.FromDateTime(now);
        if (today.Month != SeasonCalendar.December)
        {
            return [];
        }

        var lastDay = new DateOnly(today.Year, SeasonCalendar.December, LastDecemberDay);
        return Enumerable.Range(0, lastDay.DayNumber - today.DayNumber + 1)
            .Select(today.AddDays)
            .Where(day => day.Day != SeasonCalendar.ChristmasEveDay && (day != today || now.Hour < LastHour))
            .OrderBy(_ => random.Next())
            .Take(Passes)
            .Order()
            .Select(day => new SleighPassFileModel { DueAt = TimeOn(day, now, random) })
            .ToList();
    }

    public static bool Reschedule(IReadOnlyList<SleighPassFileModel> passes, DateTime now, Random random)
    {
        var today = DateOnly.FromDateTime(now);
        var missed = passes.Where(pass => pass.Status == SleighPassStatus.Scheduled && DateOnly.FromDateTime(pass.DueAt) < today).OrderBy(pass => pass.DueAt).ToList();
        foreach (var pass in missed)
        {
            var taken = passes.Where(other => other != pass && !other.ChristmasEve).Select(other => DateOnly.FromDateTime(other.DueAt)).ToHashSet();
            var day = today;
            while (taken.Contains(day) || IsChristmasEve(day))
            {
                day = day.AddDays(1);
            }

            pass.DueAt = TimeOn(day, now, random);
        }

        return missed.Count > 0;
    }

    private static bool IsChristmasEve(DateOnly day) => day.Month == SeasonCalendar.December && day.Day == SeasonCalendar.ChristmasEveDay;

    private static DateTime TimeOn(DateOnly day, DateTime now, Random random)
    {
        var nowMinute = now.Hour * MinutesPerHour + now.Minute + 1;
        var earliest = day == DateOnly.FromDateTime(now) ? Math.Max(FirstHour * MinutesPerHour, nowMinute) : FirstHour * MinutesPerHour;
        if (earliest >= LastHour * MinutesPerHour)
        {
            return now;
        }

        var minute = random.Next(earliest, LastHour * MinutesPerHour);
        return day.ToDateTime(new TimeOnly(minute / MinutesPerHour, minute % MinutesPerHour));
    }
}
