using System.Text.Json.Serialization;
using Tily.Core.Appearance;
using Tily.Core.Stats;

namespace Tily.Core.Season;

[JsonConverter(typeof(JsonStringEnumConverter<SleighPassStatus>))]
public enum SleighPassStatus
{
    [JsonStringEnumMemberName("scheduled")] Scheduled,
    [JsonStringEnumMemberName("shown")] Shown,
    [JsonStringEnumMemberName("opened")] Opened,
    [JsonStringEnumMemberName("expired")] Expired,
    [JsonStringEnumMemberName("skipped")] Skipped
}

public sealed class SleighPassFileModel
{
    public string Id { get; set; } = Guid.NewGuid().ToString("N");
    public DateTime DueAt { get; set; }
    public SleighPassStatus Status { get; set; }
    public string? Cosmetic { get; set; }
    public bool ChristmasEve { get; set; }
}

public sealed class AdventYearFileModel
{
    public Dictionary<int, DateTime> Opened { get; set; } = [];
    public bool Planned { get; set; }
    public List<SleighPassFileModel> Passes { get; set; } = [];
}

public sealed class SeasonFileModel
{
    public Dictionary<string, DateTime> Cosmetics { get; set; } = [];
    public Dictionary<int, AdventYearFileModel> Years { get; set; } = [];
}

public sealed record SeasonEventModel(string Id, int Year, string Name);

public sealed record AdventDoorModel(int Day, DateTime OpenedAt);

public sealed record AdventStateModel(int Year, IReadOnlyList<AdventDoorModel> Opened, int OpenableUntil);

public sealed record EventCosmeticStateModel(CosmeticSlot Slot, string Id, string Name, string Description, AchievementTier Tier, string Event, int? Day, bool Exclusive, DateTime? ObtainedAt, int? EventYear, bool Locked);

public sealed record SleighPassModel(string Id, EventCosmeticStateModel? Gift, bool ChristmasEve);

public sealed record SeasonStateModel(
    SeasonMode Mode,
    bool Active,
    DateOnly Today,
    SeasonEventModel Event,
    int? DaysUntilChristmas,
    AdventStateModel Advent,
    IReadOnlyList<EventCosmeticStateModel> Cosmetics,
    int SleighGiftsLeft,
    SleighPassModel? PendingGift);

public sealed record AdventDoorResultModel(int Day, EventCosmeticStateModel Cosmetic, bool AlreadyOpened, SleighPassModel? Sleigh);
