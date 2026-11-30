using Tily.Core.Season;

namespace Tily.Core.Stats;

public sealed class WinterStatsFileModel
{
    public string? Day { get; set; }
    public int Turns { get; set; }
    public int Errors { get; set; }
    public int Subagents { get; set; }
    public List<string> SeasonDays { get; set; } = [];
    public List<string> PushDays { get; set; } = [];
    public int TruceYear { get; set; }
}

public sealed partial class StatsTracker
{
    public const int WiseDayMinTurns = 5;
    private const int ChristmasEveCommitHour = 20;
    private const int TruceEvaluationDay = 27;
    private const int MaxSeasonDays = 60;
    private static readonly int[] TruceDays = [24, 25, 26];

    private bool SeasonActive => SeasonCalendar.IsActive(_seasonMode(), _clock());

    private WinterStatsFileModel Winter => _stats.Winter ??= new WinterStatsFileModel();

    private List<EventAchievementStateModel> EventAchievements() =>
        AchievementCatalog.All.Where(achievement => achievement.Event is not null).Select(achievement =>
        {
            var unlockedAt = _stats.Unlocked.TryGetValue(achievement.Id, out var at) ? at : (DateTime?)null;
            return new EventAchievementStateModel(
                achievement.Id,
                achievement.Name,
                achievement.Description,
                achievement.Tier,
                achievement.Stat,
                achievement.Goal,
                Math.Min(ValueOf(achievement.Stat), achievement.Goal),
                achievement.Event!,
                achievement.Secret,
                unlockedAt is { } unlocked ? SeasonCalendar.EventYear(unlocked) : null,
                unlockedAt,
                _stats.Unseen.Contains(achievement.Id));
        }).ToList();

    private void ObserveWinterAgents(AgentObservationModel observation, int newSubagents)
    {
        RollWinterDay();
        if (!SeasonActive)
        {
            return;
        }

        var turns = observation.Increments.Count(stat => stat == StatKind.AgentTurns);
        if (turns + observation.Errors + newSubagents > 0)
        {
            Winter.Turns += turns;
            Winter.Errors += observation.Errors;
            Winter.Subagents += newSubagents;
            MarkDirty();
        }

        Raise(StatKind.SubagentsInADay, Winter.Subagents);
        Raise(StatKind.SeasonContextPeak, observation.ContextPeak);
    }

    private void ObserveWinterStat(StatKind stat)
    {
        if (!SeasonActive)
        {
            return;
        }

        var now = _clock();
        if (stat == StatKind.Commits && IsChristmasEve(DateOnly.FromDateTime(now)) && now.Hour >= ChristmasEveCommitHour)
        {
            Increase(StatKind.ChristmasEveCommits, 1);
        }

        var today = DateOnly.FromDateTime(now);
        if (stat == StatKind.Pushes && IsTruceDay(today) && !Winter.PushDays.Contains(DayKey(today)))
        {
            Winter.PushDays.Add(DayKey(today));
            MarkDirty();
        }
    }

    private void TouchWinterDay()
    {
        RollWinterDay();
        if (!SeasonActive)
        {
            return;
        }

        var today = DayKey(DateOnly.FromDateTime(_clock()));
        if (!Winter.SeasonDays.Contains(today))
        {
            Winter.SeasonDays.Add(today);
            if (Winter.SeasonDays.Count > MaxSeasonDays)
            {
                Winter.SeasonDays.RemoveRange(0, Winter.SeasonDays.Count - MaxSeasonDays);
            }

            MarkDirty();
        }

        EvaluateTruce();
    }

    private void RollWinterDay()
    {
        var today = DayKey(DateOnly.FromDateTime(_clock()));
        if (Winter.Day == today)
        {
            return;
        }

        if (DateOnly.TryParseExact(Winter.Day, DayFormat, out var previous) && previous.Month == SeasonCalendar.December && Winter.Turns >= WiseDayMinTurns && Winter.Errors == 0)
        {
            Increase(StatKind.ErrorFreeDays, 1);
        }

        Winter.Day = today;
        Winter.Turns = 0;
        Winter.Errors = 0;
        Winter.Subagents = 0;
        MarkDirty();
    }

    private void EvaluateTruce()
    {
        var today = DateOnly.FromDateTime(_clock());
        var year = SeasonCalendar.EventYear(today);
        if (Winter.TruceYear == year || today < new DateOnly(year, SeasonCalendar.December, TruceEvaluationDay))
        {
            return;
        }

        Winter.TruceYear = year;
        MarkDirty();
        var truceDays = TruceDays.Select(day => DayKey(new DateOnly(year, SeasonCalendar.December, day))).ToList();
        if (truceDays.Any(Winter.SeasonDays.Contains) && !truceDays.Any(Winter.PushDays.Contains))
        {
            Increase(StatKind.Truces, 1);
        }
    }

    private static bool IsChristmasEve(DateOnly day) => day.Month == SeasonCalendar.December && day.Day == SeasonCalendar.ChristmasEveDay;

    private static bool IsTruceDay(DateOnly day) => day.Month == SeasonCalendar.December && TruceDays.Contains(day.Day);

    private static string DayKey(DateOnly day) => day.ToString(DayFormat);
}
