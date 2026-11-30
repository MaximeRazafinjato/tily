using Tily.Core.Season;
using Tily.Core.Stats;
using Xunit;

namespace Tily.Core.Tests.Season;

public sealed class EventCosmeticCatalogTests
{
    [Fact]
    public void All_WhenCounted_ThenTwentyFourAdventAndTenSleighCosmetics()
    {
        var counts = (EventCosmeticCatalog.All.Count, EventCosmeticCatalog.Advent.Count, EventCosmeticCatalog.Sleigh.Count);

        Assert.Equal((35, 24, 11), counts);
    }

    [Fact]
    public void Advent_WhenDaysRead_ThenEachDoorFromOneToTwentyFourOnce()
    {
        var days = EventCosmeticCatalog.Advent.Select(cosmetic => cosmetic.Day).ToList();

        Assert.Equal(Enumerable.Range(1, 24).Cast<int?>().ToList(), days);
    }

    [Fact]
    public void All_WhenIdsCompared_ThenUnique()
    {
        var ids = EventCosmeticCatalog.All.Select(cosmetic => cosmetic.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void Sleigh_WhenTiersRead_ThenRareOrLegendaryOnly()
    {
        var commons = EventCosmeticCatalog.Sleigh.Where(cosmetic => cosmetic.Tier == AchievementTier.Common).ToList();

        Assert.Empty(commons);
    }

    [Fact]
    public void OfDay_WhenLastDoor_ThenLegendary()
    {
        var cosmetic = EventCosmeticCatalog.OfDay(24);

        Assert.Equal(AchievementTier.Legendary, cosmetic.Tier);
    }

    [Fact]
    public void All_WhenRewardsCompared_ThenNoAchievementUnlocksAnEventCosmetic()
    {
        var rewarded = EventCosmeticCatalog.All.Where(cosmetic => AchievementCatalog.RewardingWith(cosmetic.Slot, cosmetic.Id) is not null).ToList();

        Assert.Empty(rewarded);
    }
}
