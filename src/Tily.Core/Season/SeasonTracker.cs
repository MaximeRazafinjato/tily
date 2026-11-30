using Tily.Core.Appearance;
using Tily.Core.Stats;

namespace Tily.Core.Season;

public sealed class SeasonTracker
{
    private readonly object _sync = new();
    private readonly SeasonRepository _repository;
    private readonly Func<SeasonMode> _mode;
    private readonly Func<DateTime> _clock;
    private readonly Random _random;
    private SeasonFileModel _season;
    private long _revision;

    public SeasonTracker(SeasonRepository repository, Func<SeasonMode> mode, Func<DateTime>? clock = null, Random? random = null)
    {
        _repository = repository;
        _mode = mode;
        _clock = clock ?? (() => DateTime.Now);
        _random = random ?? Random.Shared;
        _season = repository.Load();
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

    public bool IsActive => SeasonCalendar.IsActive(_mode(), _clock());

    public int DoorsOpened
    {
        get
        {
            lock (_sync)
            {
                return _season.Years.GetValueOrDefault(SeasonCalendar.EventYear(_clock()))?.Opened.Count ?? 0;
            }
        }
    }

    public int ExclusivesObtained
    {
        get
        {
            lock (_sync)
            {
                return EventCosmeticCatalog.Sleigh.Count(cosmetic => _season.Cosmetics.ContainsKey(cosmetic.Id));
            }
        }
    }

    public SeasonStateModel Snapshot()
    {
        lock (_sync)
        {
            var mode = _mode();
            var today = DateOnly.FromDateTime(_clock());
            var active = SeasonCalendar.IsActive(mode, today);
            var eventYear = SeasonCalendar.EventYear(today);
            var year = _season.Years.GetValueOrDefault(eventYear);
            var opened = (year?.Opened ?? []).OrderBy(entry => entry.Key).Select(entry => new AdventDoorModel(entry.Key, entry.Value)).ToList();
            var pending = year?.Passes.LastOrDefault(pass => pass is { Status: SleighPassStatus.Shown, Cosmetic: not null });
            return new SeasonStateModel(
                mode,
                active,
                today,
                new SeasonEventModel(SeasonCalendar.EventId, eventYear, SeasonCalendar.EventName(eventYear)),
                SeasonCalendar.DaysUntilChristmas(today),
                new AdventStateModel(eventYear, opened, active ? SeasonCalendar.AdventDay(today) : 0),
                EventCosmeticCatalog.All.Select(StateOf).ToList(),
                EventCosmeticCatalog.Sleigh.Count(cosmetic => !_season.Cosmetics.ContainsKey(cosmetic.Id)),
                pending is null ? null : PassOf(pending));
        }
    }

    public AdventDoorResultModel OpenDoor(int day)
    {
        lock (_sync)
        {
            var now = _clock();
            var today = DateOnly.FromDateTime(now);
            if (!SeasonCalendar.IsActive(_mode(), today))
            {
                throw new InvalidOperationException("Le calendrier de l’Avent ne s’ouvre qu’en saison de Noël.");
            }

            if (day is < 1 or > SeasonCalendar.AdventDoors)
            {
                throw new InvalidOperationException($"Le calendrier de l’Avent compte {SeasonCalendar.AdventDoors} cases, de 1 à {SeasonCalendar.AdventDoors}.");
            }

            if (day > SeasonCalendar.AdventDay(today))
            {
                throw new InvalidOperationException($"Patience : la case {day} s’ouvre le {day} décembre.");
            }

            var year = YearOf(SeasonCalendar.EventYear(today));
            var cosmetic = EventCosmeticCatalog.OfDay(day);
            if (year.Opened.ContainsKey(day))
            {
                return new AdventDoorResultModel(day, StateOf(cosmetic), true, null);
            }

            year.Opened[day] = now;
            _season.Cosmetics.TryAdd(cosmetic.Id, now);
            SleighPassModel? sleigh = null;
            if (day == SeasonCalendar.AdventDoors)
            {
                var pass = new SleighPassFileModel { DueAt = now, ChristmasEve = true };
                year.Passes.Add(pass);
                sleigh = Fire(year, pass);
            }

            Save();
            return new AdventDoorResultModel(day, StateOf(cosmetic), false, sleigh);
        }
    }

    public SleighPassModel? DuePass()
    {
        lock (_sync)
        {
            var now = _clock();
            var today = DateOnly.FromDateTime(now);
            if (!SeasonCalendar.IsActive(_mode(), today))
            {
                return null;
            }

            var eventYear = SeasonCalendar.EventYear(today);
            var year = YearOf(eventYear);
            var changed = false;
            if (!year.Planned && today.Month == SeasonCalendar.December && today.Year == eventYear)
            {
                year.Passes.AddRange(SleighPlanner.Plan(now, _random));
                year.Planned = true;
                changed = true;
            }

            changed |= SleighPlanner.Reschedule(year.Passes, now, _random);
            var due = year.Passes.Where(pass => pass.Status == SleighPassStatus.Scheduled && pass.DueAt <= now).OrderBy(pass => pass.DueAt).FirstOrDefault();
            var fired = due is null ? null : Fire(year, due);
            if (changed || due is not null)
            {
                Save();
            }

            return fired;
        }
    }

    public EventCosmeticStateModel OpenGift(string passId)
    {
        lock (_sync)
        {
            var pass = _season.Years.Values.SelectMany(year => year.Passes).FirstOrDefault(candidate => candidate.Id == passId);
            if (pass is not { Status: SleighPassStatus.Shown, Cosmetic: { } cosmeticId } || EventCosmeticCatalog.Sleigh.FirstOrDefault(cosmetic => cosmetic.Id == cosmeticId) is not { } cosmetic)
            {
                throw new InvalidOperationException("Ce cadeau n’est plus disponible.");
            }

            pass.Status = SleighPassStatus.Opened;
            _season.Cosmetics.TryAdd(cosmetic.Id, _clock());
            Save();
            return StateOf(cosmetic);
        }
    }

    public bool IsObtained(string id)
    {
        lock (_sync)
        {
            return _season.Cosmetics.ContainsKey(id);
        }
    }

    public string? LockedReason(CompanionOutfitModel? stored, CompanionOutfitModel? requested)
    {
        var lockedBy = StatsTracker.SlotsOf(requested)
            .Where(entry => entry.Id is not null && entry.Id != StatsTracker.SlotsOf(stored).First(current => current.Slot == entry.Slot).Id)
            .Select(entry => EventCosmeticCatalog.Find(entry.Slot, entry.Id!))
            .OfType<EventCosmeticDefinitionModel>()
            .FirstOrDefault(cosmetic => !IsObtained(cosmetic.Id));
        return lockedBy switch
        {
            null => null,
            { Day: { } day } => $"Ce cosmétique de Noël est verrouillé : ouvrez la case {day} du calendrier de l’Avent.",
            _ => "Ce cosmétique de Noël est verrouillé : il ne se trouve que dans un cadeau du traîneau du Père Noël."
        };
    }

    public void UnlockAll()
    {
        lock (_sync)
        {
            var now = _clock();
            EventCosmeticCatalog.All.ToList().ForEach(cosmetic => _season.Cosmetics.TryAdd(cosmetic.Id, now));
            Save();
        }
    }

    public SleighPassModel SummonSleigh()
    {
        lock (_sync)
        {
            var now = _clock();
            var year = YearOf(SeasonCalendar.EventYear(DateOnly.FromDateTime(now)));
            var pass = new SleighPassFileModel { DueAt = now, ChristmasEve = true };
            year.Passes.Add(pass);
            var fired = Fire(year, pass) ?? PassOf(pass);
            Save();
            return fired;
        }
    }

    public void Reset()
    {
        lock (_sync)
        {
            _season = new SeasonFileModel();
            Save();
        }
    }

    private SleighPassModel? Fire(AdventYearFileModel year, SleighPassFileModel pass)
    {
        year.Passes.Where(other => other.Status == SleighPassStatus.Shown).ToList().ForEach(other => other.Status = SleighPassStatus.Expired);
        var remaining = EventCosmeticCatalog.Sleigh.Where(cosmetic => !_season.Cosmetics.ContainsKey(cosmetic.Id)).ToList();
        if (remaining.Count == 0 && !pass.ChristmasEve)
        {
            pass.Status = SleighPassStatus.Skipped;
            return null;
        }

        pass.Cosmetic = remaining.Count == 0 ? null : remaining[_random.Next(remaining.Count)].Id;
        pass.Status = pass.Cosmetic is null ? SleighPassStatus.Opened : SleighPassStatus.Shown;
        return PassOf(pass);
    }

    private SleighPassModel PassOf(SleighPassFileModel pass)
    {
        var gift = pass.Cosmetic is null ? null : EventCosmeticCatalog.Sleigh.FirstOrDefault(cosmetic => cosmetic.Id == pass.Cosmetic);
        return new SleighPassModel(pass.Id, gift is null ? null : StateOf(gift), pass.ChristmasEve);
    }

    private EventCosmeticStateModel StateOf(EventCosmeticDefinitionModel cosmetic)
    {
        var obtainedAt = _season.Cosmetics.TryGetValue(cosmetic.Id, out var at) ? at : (DateTime?)null;
        return new EventCosmeticStateModel(
            cosmetic.Slot,
            cosmetic.Id,
            cosmetic.Name,
            cosmetic.Description,
            cosmetic.Tier,
            SeasonCalendar.EventId,
            cosmetic.Day,
            cosmetic.Exclusive,
            obtainedAt,
            obtainedAt is { } obtained ? SeasonCalendar.EventYear(obtained) : null,
            obtainedAt is null);
    }

    private AdventYearFileModel YearOf(int eventYear)
    {
        if (!_season.Years.TryGetValue(eventYear, out var year))
        {
            year = new AdventYearFileModel();
            _season.Years[eventYear] = year;
        }

        return year;
    }

    private void Save()
    {
        _repository.Save(_season);
        _revision++;
    }
}
