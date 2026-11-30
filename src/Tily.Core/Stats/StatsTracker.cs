using Tily.Core.Agents;
using Tily.Core.Appearance;
using Tily.Core.Session;

namespace Tily.Core.Stats;

public sealed record StatValueModel(StatKind Stat, StatGroup Group, string Label, long Value);

public sealed record AchievementStateModel(string Id, string Name, string Description, AchievementTier Tier, StatKind Stat, long Goal, long Progress, CosmeticRefModel Reward, DateTime? UnlockedAt, bool Locked, bool Unseen);

public sealed record AchievementsSnapshotModel(bool Enabled, IReadOnlyList<StatValueModel> Stats, IReadOnlyList<AchievementStateModel> Achievements);

public sealed class StatsTracker
{
    public const int MaxRemembered = 1000;
    private const string DayFormat = "yyyy-MM-dd";
    private const int NightEndHour = 5;

    private readonly object _sync = new();
    private readonly StatsRepository _repository;
    private readonly Func<long> _shinyEncounters;
    private readonly Func<DateTime> _clock;
    private readonly AgentStatsObserver _agents = new();
    private readonly HashSet<string> _knownLayout = new(StringComparer.Ordinal);
    private StatsFileModel _stats;
    private bool _layoutSeeded;
    private bool _dirty;
    private long _revision;

    public StatsTracker(StatsRepository repository, Func<long> shinyEncounters, Func<DateTime>? clock = null)
    {
        _repository = repository;
        _shinyEncounters = shinyEncounters;
        _clock = clock ?? (() => DateTime.Now);
        _stats = repository.Load();
    }

    public long Revision
    {
        get
        {
            lock (_sync)
            {
                return _revision;
            }
        }
    }

    public long Value(StatKind stat)
    {
        lock (_sync)
        {
            return ValueOf(stat);
        }
    }

    public IReadOnlyList<AchievementDefinitionModel> Add(StatKind stat, long amount = 1) => Change(() => Increase(stat, amount));

    public IReadOnlyList<AchievementDefinitionModel> ObserveAgents(IReadOnlyList<PaneAgentModel> agents) =>
        Change(() =>
        {
            var observation = _agents.Observe(agents);
            observation.Increments.ToList().ForEach(stat => Increase(stat, 1));
            Increase(StatKind.AgentSessions, Remember(_stats.Sessions, observation.Sessions));
            Increase(StatKind.Subagents, Remember(_stats.Subagents, observation.Subagents));
            Raise(StatKind.ContextPeak, observation.ContextPeak);
            Raise(StatKind.ParallelAgents, observation.Working);
        });

    public IReadOnlyList<AchievementDefinitionModel> ObserveSession(SessionModel session) =>
        Change(() =>
        {
            var tabs = session.Workspaces.SelectMany(workspace => workspace.Tabs).Concat(session.Closed.Select(closed => closed.Tab)).ToList();
            var created = new Dictionary<StatKind, long>
            {
                [StatKind.WorkspacesCreated] = session.Workspaces.Count(workspace => _knownLayout.Add($"w:{workspace.Id}")),
                [StatKind.TabsCreated] = tabs.Count(tab => _knownLayout.Add($"t:{tab.Id}")),
                [StatKind.PanesCreated] = tabs.SelectMany(tab => SplitTree.Panes(tab.Tree)).Count(pane => _knownLayout.Add($"p:{pane.Id}"))
            };
            if (_layoutSeeded)
            {
                created.ToList().ForEach(entry => Increase(entry.Key, entry.Value));
            }

            _layoutSeeded = true;
        });

    public IReadOnlyList<AchievementDefinitionModel> RecordDay() => Change(TouchDay);

    public IReadOnlyList<AchievementDefinitionModel> RecordMinute() =>
        Change(() =>
        {
            Increase(StatKind.MinutesOpen, 1);
            if (_clock().Hour < NightEndHour)
            {
                Increase(StatKind.NightMinutes, 1);
            }

            TouchDay();
        });

    public IReadOnlyList<AchievementDefinitionModel> Evaluate() => Change(() => { });

    public bool MarkSeen(string achievementId)
    {
        lock (_sync)
        {
            if (!_stats.Unseen.Remove(achievementId))
            {
                return false;
            }

            Save();
            return true;
        }
    }

    public void UnlockAll()
    {
        lock (_sync)
        {
            var now = _clock();
            foreach (var achievement in AchievementCatalog.All)
            {
                _stats.Unlocked.TryAdd(achievement.Id, now);
            }

            Save();
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _stats = new StatsFileModel();
            TouchDay();
            Save();
        }
    }

    public void Flush()
    {
        lock (_sync)
        {
            if (_dirty)
            {
                Save();
            }
        }
    }

    public bool IsLocked(CosmeticSlot slot, string id)
    {
        lock (_sync)
        {
            return AchievementCatalog.RewardingWith(slot, id) is { } achievement && !_stats.Unlocked.ContainsKey(achievement.Id);
        }
    }

    public string? LockedReason(CompanionOutfitModel? stored, CompanionOutfitModel? requested)
    {
        var lockedBy = SlotsOf(requested)
            .Where(entry => entry.Id is not null && entry.Id != SlotsOf(stored).First(current => current.Slot == entry.Slot).Id && IsLocked(entry.Slot, entry.Id))
            .Select(entry => AchievementCatalog.RewardingWith(entry.Slot, entry.Id!)!)
            .FirstOrDefault();
        return lockedBy is null ? null : $"Ce cosmétique est verrouillé : débloquez le succès « {lockedBy.Name} » ({lockedBy.Description.TrimEnd('.')}).";
    }

    public AchievementsSnapshotModel Snapshot(bool enabled)
    {
        lock (_sync)
        {
            var stats = StatCatalog.All.Select(definition => new StatValueModel(definition.Stat, definition.Group, definition.Label, ValueOf(definition.Stat))).ToList();
            var achievements = AchievementCatalog.All.Select(achievement =>
            {
                var unlockedAt = _stats.Unlocked.TryGetValue(achievement.Id, out var at) ? at : (DateTime?)null;
                return new AchievementStateModel(
                    achievement.Id,
                    achievement.Name,
                    achievement.Description,
                    achievement.Tier,
                    achievement.Stat,
                    achievement.Goal,
                    Math.Min(ValueOf(achievement.Stat), achievement.Goal),
                    achievement.Reward,
                    unlockedAt,
                    enabled && unlockedAt is null,
                    _stats.Unseen.Contains(achievement.Id));
            }).ToList();
            return new AchievementsSnapshotModel(enabled, stats, achievements);
        }
    }

    private IReadOnlyList<AchievementDefinitionModel> Change(Action change)
    {
        lock (_sync)
        {
            change();
            var unlocked = AchievementCatalog.All.Where(achievement => !_stats.Unlocked.ContainsKey(achievement.Id) && ValueOf(achievement.Stat) >= achievement.Goal).ToList();
            if (unlocked.Count == 0)
            {
                return [];
            }

            var now = _clock();
            foreach (var achievement in unlocked)
            {
                _stats.Unlocked[achievement.Id] = now;
                _stats.Unseen.Add(achievement.Id);
            }

            Save();
            return unlocked;
        }
    }

    private long ValueOf(StatKind stat) => stat == StatKind.ShinyEncounters ? _shinyEncounters() : _stats.Counters.GetValueOrDefault(stat);

    private void Increase(StatKind stat, long amount)
    {
        if (amount <= 0)
        {
            return;
        }

        _stats.Counters[stat] = _stats.Counters.GetValueOrDefault(stat) + amount;
        MarkDirty();
    }

    private void Raise(StatKind stat, long value)
    {
        if (value <= _stats.Counters.GetValueOrDefault(stat))
        {
            return;
        }

        _stats.Counters[stat] = value;
        MarkDirty();
    }

    private void TouchDay()
    {
        var today = DateOnly.FromDateTime(_clock());
        var lastDay = DateOnly.TryParseExact(_stats.LastDay, DayFormat, out var parsed) ? parsed : (DateOnly?)null;
        if (lastDay == today)
        {
            return;
        }

        _stats.Streak = lastDay == today.AddDays(-1) ? _stats.Streak + 1 : 1;
        _stats.LastDay = today.ToString(DayFormat);
        Increase(StatKind.DaysUsed, 1);
        Raise(StatKind.BestStreak, _stats.Streak);
    }

    private void MarkDirty()
    {
        _dirty = true;
        _revision++;
    }

    private static int Remember(List<string> remembered, IEnumerable<string> ids)
    {
        var added = 0;
        foreach (var id in ids.Where(id => id.Length > 0).Distinct(StringComparer.Ordinal))
        {
            if (remembered.Contains(id, StringComparer.Ordinal))
            {
                continue;
            }

            remembered.Add(id);
            added++;
        }

        if (remembered.Count > MaxRemembered)
        {
            remembered.RemoveRange(0, remembered.Count - MaxRemembered);
        }

        return added;
    }

    private static IEnumerable<(CosmeticSlot Slot, string? Id)> SlotsOf(CompanionOutfitModel? outfit) =>
    [
        (CosmeticSlot.Hat, outfit?.Hat),
        (CosmeticSlot.Face, outfit?.Face),
        (CosmeticSlot.Skin, outfit?.Skin),
        (CosmeticSlot.Trail, outfit?.Trail),
        (CosmeticSlot.Animation, outfit?.Animation)
    ];

    private void Save()
    {
        _repository.Save(_stats);
        _dirty = false;
        _revision++;
    }
}
