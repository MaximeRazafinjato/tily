using Tily.Core.Appearance;
using Tily.Core.Season;
using Xunit;

namespace Tily.Core.Tests.Season;

public sealed class SeasonTrackerTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));
    private DateTime _now = new(2026, 12, 10, 14, 0, 0, DateTimeKind.Local);
    private SeasonMode _mode = SeasonMode.Auto;

    public SeasonTrackerTests()
    {
        Directory.CreateDirectory(_directory);
    }

    [Fact]
    public void OpenDoor_WhenFutureDoor_ThenRefusedInFrench()
    {
        var tracker = Tracker();

        var error = Assert.Throws<InvalidOperationException>(() => tracker.OpenDoor(11));

        Assert.Equal("Patience : la case 11 s’ouvre le 11 décembre.", error.Message);
    }

    [Fact]
    public void OpenDoor_WhenPastDoor_ThenOpenedAndCosmeticObtained()
    {
        var tracker = Tracker();

        var result = tracker.OpenDoor(3);

        Assert.Equal((false, false, 2026), (result.AlreadyOpened, result.Cosmetic.Locked, result.Cosmetic.EventYear));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(25)]
    public void OpenDoor_WhenOutOfRange_ThenRefused(int day)
    {
        var tracker = Tracker();

        var error = Assert.Throws<InvalidOperationException>(() => tracker.OpenDoor(day));

        Assert.Equal("Le calendrier de l’Avent compte 24 cases, de 1 à 24.", error.Message);
    }

    [Fact]
    public void OpenDoor_WhenSeasonInactive_ThenRefused()
    {
        _mode = SeasonMode.Never;
        var tracker = Tracker();

        var error = Assert.Throws<InvalidOperationException>(() => tracker.OpenDoor(1));

        Assert.Equal("Le calendrier de l’Avent ne s’ouvre qu’en saison de Noël.", error.Message);
    }

    [Fact]
    public void OpenDoor_WhenOpenedTwice_ThenSecondReportsAlreadyOpenedWithoutDuplicate()
    {
        var tracker = Tracker();
        var first = tracker.OpenDoor(5);

        var second = tracker.OpenDoor(5);

        Assert.Equal((true, first.Cosmetic.ObtainedAt, 1), (second.AlreadyOpened, second.Cosmetic.ObtainedAt, tracker.DoorsOpened));
    }

    [Fact]
    public void OpenDoor_WhenLastDoor_ThenSleighPassesWithAnExclusiveGift()
    {
        _now = new DateTime(2026, 12, 24, 9, 0, 0);
        var tracker = Tracker();

        var result = tracker.OpenDoor(24);

        Assert.True(result.Sleigh is { ChristmasEve: true, Gift.Exclusive: true });
    }

    [Fact]
    public void SummonSleigh_WhenCalled_ThenPassesAtOnceWithAnExclusiveGift()
    {
        var tracker = Tracker();

        var pass = tracker.SummonSleigh();

        Assert.True(pass.Gift is { Exclusive: true });
    }

    [Fact]
    public void Snapshot_WhenReloaded_ThenDoorsAndCosmeticsKept()
    {
        Tracker().OpenDoor(2);

        var snapshot = Tracker().Snapshot();

        Assert.Equal(("2", false), (string.Join(",", snapshot.Advent.Opened.Select(door => door.Day)), snapshot.Cosmetics.Single(cosmetic => cosmetic.Day == 2).Locked));
    }

    [Fact]
    public void Snapshot_WhenOutsideSeason_ThenObtainedCosmeticStaysUnlocked()
    {
        Tracker().OpenDoor(1);
        _now = new DateTime(2027, 3, 1, 10, 0, 0);

        var snapshot = Tracker().Snapshot();

        Assert.Equal((false, false, 0), (snapshot.Active, snapshot.Cosmetics.Single(cosmetic => cosmetic.Day == 1).Locked, snapshot.Advent.OpenableUntil));
    }

    [Fact]
    public void DuePass_WhenPassDue_ThenGiftReservedUntilOpened()
    {
        var tracker = Tracker();
        var pass = FirstPass(tracker);

        var gift = tracker.OpenGift(pass.Id);

        Assert.Equal((pass.Gift!.Id, false, 10), (gift.Id, gift.Locked, tracker.Snapshot().SleighGiftsLeft));
    }

    [Fact]
    public void OpenGift_WhenOpenedTwice_ThenRefused()
    {
        var tracker = Tracker();
        var pass = FirstPass(tracker);
        tracker.OpenGift(pass.Id);

        var error = Assert.Throws<InvalidOperationException>(() => tracker.OpenGift(pass.Id));

        Assert.Equal("Ce cadeau n’est plus disponible.", error.Message);
    }

    [Fact]
    public void DuePass_WhenEveryGiftOpened_ThenNeverTheSameCosmeticTwiceAndStopsAfterEleven()
    {
        _now = new DateTime(2026, 12, 1, 8, 0, 0);
        var tracker = Tracker();
        var gifts = new List<string>();

        for (var minute = 0; minute < 40 * 24 * 60; minute += 30)
        {
            _now = new DateTime(2026, 12, 1, 8, 0, 0).AddMinutes(minute);
            if (tracker.DuePass() is { Gift: { } gift } pass)
            {
                gifts.Add(gift.Id);
                tracker.OpenGift(pass.Id);
            }
        }

        Assert.Equal((11, 11, 0), (gifts.Count, gifts.Distinct().Count(), tracker.Snapshot().SleighGiftsLeft));
    }

    [Fact]
    public void DuePass_WhenGiftIgnored_ThenExpiresAtNextPassAndCosmeticStaysInThePool()
    {
        var tracker = Tracker();
        var ignored = FirstPass(tracker);
        var next = NextPass(tracker);

        var error = Assert.Throws<InvalidOperationException>(() => tracker.OpenGift(ignored.Id));

        Assert.Equal((11, true, "Ce cadeau n’est plus disponible."), (tracker.Snapshot().SleighGiftsLeft, next.Gift is not null, error.Message));
    }

    [Fact]
    public void DuePass_WhenTilyClosedAtPassTime_ThenFiresAtNextLaunchTheSameDay()
    {
        _now = new DateTime(2026, 12, 1, 8, 0, 0);
        Tracker().DuePass();
        var planned = PlannedPasses().OrderBy(pass => pass.DueAt).First();
        _now = planned.DueAt.AddHours(3);

        var pass = Tracker().DuePass();

        Assert.Equal(planned.Id, pass?.Id);
    }

    [Fact]
    public void DuePass_WhenSeasonDisabled_ThenNoPass()
    {
        _mode = SeasonMode.Never;
        var tracker = Tracker();

        var pass = tracker.DuePass();

        Assert.Null(pass);
    }

    [Fact]
    public void LockedReason_WhenAdventCosmeticNotObtained_ThenNamesItsDoor()
    {
        var tracker = Tracker();

        var reason = tracker.LockedReason(null, new CompanionOutfitModel(Hat: "santaHat"));

        Assert.Equal("Ce cosmétique de Noël est verrouillé : ouvrez la case 1 du calendrier de l’Avent.", reason);
    }

    [Fact]
    public void LockedReason_WhenAdventCosmeticObtained_ThenAccepted()
    {
        var tracker = Tracker();
        tracker.OpenDoor(1);

        var reason = tracker.LockedReason(null, new CompanionOutfitModel(Hat: "santaHat"));

        Assert.Null(reason);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private SeasonTracker Tracker() => new(new SeasonRepository(_directory), () => _mode, () => _now, new Random(11));

    private SleighPassModel FirstPass(SeasonTracker tracker)
    {
        _now = new DateTime(2026, 12, 1, 8, 0, 0);
        return NextPass(tracker);
    }

    private SleighPassModel NextPass(SeasonTracker tracker)
    {
        for (var step = 0; step < 31 * 24 * 2; step++)
        {
            _now = _now.AddMinutes(30);
            if (tracker.DuePass() is { } pass)
            {
                return pass;
            }
        }

        throw new InvalidOperationException("Aucun passage du traîneau.");
    }

    private List<SleighPassFileModel> PlannedPasses() => new SeasonRepository(_directory).Load().Years[2026].Passes;
}
