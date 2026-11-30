using Tily.Core.Appearance;
using Tily.Core.Season;
using Tily.Core.Stats;
using Xunit;

namespace Tily.Core.Tests.Stats;

public sealed class AchievementCatalogTests
{
    private static readonly Dictionary<CosmeticSlot, IReadOnlySet<string>> Cosmetics = new()
    {
        [CosmeticSlot.Hat] = CompanionOutfitModel.Hats,
        [CosmeticSlot.Face] = CompanionOutfitModel.Faces,
        [CosmeticSlot.Skin] = CompanionOutfitModel.Skins,
        [CosmeticSlot.Trail] = CompanionOutfitModel.Trails,
        [CosmeticSlot.Animation] = CompanionOutfitModel.Animations
    };

    [Fact]
    public void All_WhenEveryCosmeticListed_ThenEachIsFreeRewardedOrFromAnEventExactlyOnce()
    {
        var rewards = AchievementCatalog.All.Select(achievement => achievement.Reward).OfType<CosmeticRefModel>()
            .Concat(AchievementCatalog.FreeCosmetics)
            .Concat(EventCosmeticCatalog.All.Select(cosmetic => new CosmeticRefModel(cosmetic.Slot, cosmetic.Id)))
            .ToList();

        var expected = Cosmetics.SelectMany(entry => entry.Value.Select(id => new CosmeticRefModel(entry.Key, id))).OrderBy(Key).ToList();

        Assert.Equal(expected, rewards.OrderBy(Key).ToList());
    }

    [Fact]
    public void All_WhenEventAchievementsRead_ThenNoneRewardsACosmeticAndOthersAllDo()
    {
        var mismatched = AchievementCatalog.All.Where(achievement => (achievement.Event is null) == (achievement.Reward is null)).Select(achievement => achievement.Id).ToList();

        Assert.Empty(mismatched);
    }

    [Fact]
    public void All_WhenNoelAchievementsCounted_ThenElevenWithTwoSecrets()
    {
        var noel = AchievementCatalog.All.Where(achievement => achievement.Event == SeasonCalendar.EventId).ToList();

        Assert.Equal((11, 2), (noel.Count, noel.Count(achievement => achievement.Secret)));
    }

    [Fact]
    public void All_WhenIdsCompared_ThenUnique()
    {
        var ids = AchievementCatalog.All.Select(achievement => achievement.Id).ToList();

        Assert.Equal(ids.Count, ids.Distinct(StringComparer.Ordinal).Count());
    }

    [Fact]
    public void All_WhenGoalsRead_ThenStrictlyPositive()
    {
        Assert.All(AchievementCatalog.All, achievement => Assert.True(achievement.Goal > 0, achievement.Id));
    }

    [Fact]
    public void All_WhenStatsRead_ThenEachStatIsCatalogued()
    {
        var catalogued = StatCatalog.All.Select(definition => definition.Stat).ToHashSet();

        Assert.All(AchievementCatalog.All, achievement => Assert.Contains(achievement.Stat, catalogued));
    }

    private static string Key(CosmeticRefModel reward) => $"{reward.Slot}:{reward.Id}";
}
