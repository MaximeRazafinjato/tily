using Tily.Core.Agents;
using Tily.Core.Appearance;
using Tily.Core.Season;
using Tily.Core.Session;
using Tily.Core.Stats;

namespace Tily.Host.Bridge;

public sealed class StatsFeed : IDisposable
{
    private static readonly TimeSpan MinuteInterval = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan PublishDelay = TimeSpan.FromSeconds(1);
    private static readonly HashSet<string> ConflictOperations = ["git.resolve", "git.resolveText", "git.takeSide"];

    private readonly Action<object> _broadcast;
    private readonly Action<object> _announce;
    private readonly Timer _publish;
    private readonly object _publishLock = new();
    private Timer? _minutes;
    private long _publishedRevision = -1;
    private int _publishArmed;

    public StatsFeed(string dataDirectory, Func<long> shinyEncounters, Func<bool> seasonEnabled, Action<object> broadcast, Action<object> announce)
    {
        _broadcast = broadcast;
        _announce = announce;
        Tracker = new StatsTracker(new StatsRepository(dataDirectory), shinyEncounters, seasonEnabled: seasonEnabled);
        _publish = new Timer(_ => PublishArmed());
    }

    public StatsTracker Tracker { get; }

    public void Start()
    {
        Apply(Tracker.RecordDay());
        _minutes = new Timer(_ => Apply(Tracker.RecordMinute(), true), null, MinuteInterval, MinuteInterval);
    }

    public AchievementsSnapshotModel Snapshot() => Tracker.Snapshot(true);

    public string? LockedReason(CompanionOutfitModel? stored, CompanionOutfitModel? requested) => Tracker.LockedReason(stored, requested);

    public void Add(StatKind stat, long amount = 1) => Apply(Tracker.Add(stat, amount));

    public void RaiseTo(StatKind stat, long value) => Apply(Tracker.RaiseTo(stat, value));

    public void ObserveAgents(IReadOnlyList<PaneAgentModel> agents) => Apply(Tracker.ObserveAgents(agents));

    public void ObserveSession(SessionModel session) => Apply(Tracker.ObserveSession(session));

    public void GitOperationSucceeded(BridgeCommandModel command)
    {
        if (command.Type == "git.commit")
        {
            Add(StatKind.Commits);
        }

        if (command.Type is "git.push" or "git.pushBranch" || command is { Type: "git.commit", Push: true })
        {
            Add(StatKind.Pushes);
        }

        if (ConflictOperations.Contains(command.Type))
        {
            Add(StatKind.ConflictsResolved, command.Type == "git.resolve" ? Math.Max(1, command.Files?.Length ?? 0) : 1);
        }
    }

    public void Handle(BridgeCommandModel command)
    {
        switch (command.Type)
        {
            case "stats.add":
                var stat = command.Stat ?? throw new InvalidOperationException("Statistique manquante.");
                if (!StatCatalog.ReportedByInterface(stat))
                {
                    throw new InvalidOperationException("Cette statistique est tenue par Tily, l’interface ne peut pas la modifier.");
                }

                Add(stat);
                break;
            case "achievements.seen":
                if (Tracker.MarkSeen(command.Achievement ?? throw new InvalidOperationException("Succès manquant.")))
                {
                    PublishSoon();
                }

                break;
            case "achievements.unlockAll":
                Tracker.UnlockAll();
                Publish(true);
                break;
            case "achievements.reset":
                Tracker.Reset();
                Publish(true);
                break;
            default:
                throw new InvalidOperationException($"Message inconnu : {command.Type}");
        }
    }

    public void Publish(bool force)
    {
        lock (_publishLock)
        {
            if (!force && Tracker.Revision == _publishedRevision)
            {
                return;
            }

            _publishedRevision = Tracker.Revision;
            _broadcast(new { type = "achievements.state", achievements = Snapshot() });
        }
    }

    private void Apply(IReadOnlyList<AchievementDefinitionModel> unlocked, bool flush = false)
    {
        var regular = unlocked.Where(achievement => achievement.Event is null).ToList();
        if (regular.Count > 0)
        {
            _announce(new { type = "achievements.unlocked", achievements = regular.Select(achievement => new { id = achievement.Id, name = achievement.Name, description = achievement.Description, tier = achievement.Tier, reward = achievement.Reward }).ToList() });
        }

        var seasonal = unlocked.Where(achievement => achievement.Event is not null).ToList();
        if (seasonal.Count > 0)
        {
            var eventYear = SeasonCalendar.EventYear(DateTime.Now);
            _announce(new { type = "events.unlocked", achievements = seasonal.Select(achievement => new { id = achievement.Id, name = achievement.Name, description = achievement.Description, tier = achievement.Tier, @event = achievement.Event, eventYear, secret = achievement.Secret }).ToList() });
        }

        if (flush)
        {
            Tracker.Flush();
        }

        PublishSoon();
    }

    private void PublishSoon()
    {
        if (Interlocked.Exchange(ref _publishArmed, 1) == 0)
        {
            _publish.Change(PublishDelay, Timeout.InfiniteTimeSpan);
        }
    }

    private void PublishArmed()
    {
        Interlocked.Exchange(ref _publishArmed, 0);
        Publish(false);
    }

    public void Dispose()
    {
        _minutes?.Dispose();
        _publish.Dispose();
        Tracker.Flush();
    }
}
