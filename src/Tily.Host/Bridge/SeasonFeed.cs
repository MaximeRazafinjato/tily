using Tily.Core.Appearance;
using Tily.Core.Season;
using Tily.Core.Stats;

namespace Tily.Host.Bridge;

public sealed class SeasonFeed : IDisposable
{
    private static readonly TimeSpan CheckInterval = TimeSpan.FromSeconds(30);

    private readonly StatsFeed _stats;
    private readonly Action<object> _broadcast;
    private readonly Action<object> _announce;
    private readonly object _publishLock = new();
    private Timer? _checks;
    private string? _publishedKey;

    public SeasonFeed(string dataDirectory, Func<SeasonMode> mode, StatsFeed stats, Action<object> broadcast, Action<object> announce)
    {
        _stats = stats;
        _broadcast = broadcast;
        _announce = announce;
        Tracker = new SeasonTracker(new SeasonRepository(dataDirectory), mode);
    }

    public SeasonTracker Tracker { get; }

    public void Start() => _checks = new Timer(_ => Check(), null, CheckInterval, CheckInterval);

    public SeasonStateModel Snapshot() => Tracker.Snapshot();

    public string? LockedReason(CompanionOutfitModel? stored, CompanionOutfitModel? requested) => Tracker.LockedReason(stored, requested);

    public void Check()
    {
        if (Tracker.DuePass() is { } pass)
        {
            _announce(new { type = "season.sleigh", pass });
        }

        Publish(false);
    }

    public void Handle(BridgeCommandModel command, Action<object> reply)
    {
        switch (command.Type)
        {
            case "season.openDoor":
                var door = Tracker.OpenDoor(command.Day);
                reply(new { type = "season.doorOpened", door });
                if (!door.AlreadyOpened)
                {
                    _stats.RaiseTo(StatKind.AdventDoors, Tracker.DoorsOpened);
                }

                if (door.Sleigh is { } sleigh)
                {
                    _announce(new { type = "season.sleigh", pass = sleigh });
                }

                Publish(false);
                break;
            case "season.giftOpened":
                var passId = command.Pass ?? throw new InvalidOperationException("Passage du traîneau manquant.");
                var cosmetic = Tracker.OpenGift(passId);
                reply(new { type = "season.giftReceived", pass = passId, cosmetic });
                _stats.RaiseTo(StatKind.SleighGifts, Tracker.ExclusivesObtained);
                Publish(false);
                break;
            case "season.adminSleigh":
                _announce(new { type = "season.sleigh", pass = Tracker.SummonSleigh() });
                Publish(false);
                break;
            case "season.adminReset":
                Tracker.Reset();
                Publish(true);
                break;
            case "season.sleighClicked":
                _stats.Add(StatKind.SleighGreetings);
                break;
            default:
                throw new InvalidOperationException($"Message inconnu : {command.Type}");
        }
    }

    public void Administer(string commandType)
    {
        switch (commandType)
        {
            case "achievements.unlockAll":
                Tracker.UnlockAll();
                Publish(true);
                break;
            case "achievements.reset":
                Tracker.Reset();
                Publish(true);
                break;
        }
    }

    public void Publish(bool force)
    {
        lock (_publishLock)
        {
            var season = Tracker.Snapshot();
            var key = $"{Tracker.Revision}|{season.Today}|{season.Mode}|{season.Active}";
            if (!force && key == _publishedKey)
            {
                return;
            }

            _publishedKey = key;
            _broadcast(new { type = "season.state", season });
        }
    }

    public void Dispose() => _checks?.Dispose();
}
