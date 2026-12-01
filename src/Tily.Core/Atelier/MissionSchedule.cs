using System.Globalization;
using Tily.Core.Session;

namespace Tily.Core.Atelier;

public static class MissionSchedule
{
    public const string Hourly = "hour";
    public const string Daily = "day";
    public const string Weekly = "week";
    private const string TimeFormat = "HH:mm";

    public static bool IsValid(MissionRecurrenceModel recurrence) =>
        recurrence.Every switch
        {
            Hourly => true,
            Daily => TimeOf(recurrence.At) is not null,
            Weekly => TimeOf(recurrence.At) is not null && recurrence.Day is >= 0 and <= 6,
            _ => false
        };

    public static DateTime Next(MissionRecurrenceModel recurrence, DateTime after)
    {
        if (recurrence.Every == Hourly)
        {
            return after.AddHours(1);
        }

        var time = TimeOf(recurrence.At) ?? TimeSpan.Zero;
        var candidate = after.Date + time;
        while (candidate <= after || (recurrence.Every == Weekly && (int)candidate.DayOfWeek != recurrence.Day))
        {
            candidate = candidate.AddDays(1);
        }

        return candidate;
    }

    public static IReadOnlyList<string> Due(SessionModel session, DateTime nowUtc) =>
        session.Workspaces
            .Where(workspace => workspace.Mission is { Recurrence: { } recurrence } && IsValid(recurrence))
            .Where(workspace => Next(workspace.Mission!.Recurrence!, (workspace.Mission.LastRunUtc ?? workspace.Mission.CreatedAtUtc).ToLocalTime()) <= nowUtc.ToLocalTime())
            .Select(workspace => workspace.Mission!.Id)
            .ToList();

    private static TimeSpan? TimeOf(string? text) =>
        TimeSpan.TryParseExact(text, @"hh\:mm", CultureInfo.InvariantCulture, out var time) && time < TimeSpan.FromDays(1) ? time : null;

    public static string Describe(DateTime when) => when.ToString($"dd/MM {TimeFormat}", CultureInfo.InvariantCulture);
}
