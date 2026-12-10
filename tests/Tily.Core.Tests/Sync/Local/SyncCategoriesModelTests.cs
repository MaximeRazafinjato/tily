using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncCategoriesModelTests
{
    [Theory]
    [InlineData(SyncCategory.Addresses)]
    [InlineData(SyncCategory.Notes)]
    [InlineData(SyncCategory.Text)]
    public void Includes_WhenDependentCategoryCheckedWithoutSession_ThenFalse(SyncCategory category)
    {
        var categories = SyncCategoriesModel.Default.With(category, true).With(SyncCategory.Session, false);

        var included = categories.Includes(category);

        Assert.False(included);
    }

    [Theory]
    [InlineData(SyncCategory.Addresses)]
    [InlineData(SyncCategory.Notes)]
    [InlineData(SyncCategory.Text)]
    public void Includes_WhenDependentCategoryCheckedWithSession_ThenTrue(SyncCategory category)
    {
        var categories = SyncCategoriesModel.Default.With(category, true);

        var included = categories.Includes(category);

        Assert.True(included);
    }

    [Fact]
    public void Includes_WhenSessionUnchecked_ThenKeepsIndependentCategories()
    {
        var categories = SyncCategoriesModel.Default.With(SyncCategory.Session, false);

        var included = categories.Included();

        Assert.Equal([SyncCategory.Preferences, SyncCategory.Shortcuts], included);
    }

    [Fact]
    public void With_WhenUnknownCategory_ThenThrowsInFrench()
    {
        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => SyncCategoriesModel.Default.With((SyncCategory)42, true));

        Assert.StartsWith("Catégorie de synchronisation inconnue.", exception.Message);
    }
}
