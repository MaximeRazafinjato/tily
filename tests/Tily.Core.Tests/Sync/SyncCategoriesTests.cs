using Tily.Core.Sync;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCategoriesTests
{
    [Fact]
    public void All_WhenListed_ThenContainsEachCategoryOnceInOrder()
    {
        var categories = SyncCategories.All;

        Assert.Equal(Enum.GetValues<SyncCategory>(), categories);
    }

    [Theory]
    [InlineData(SyncCategory.Preferences, "preferences")]
    [InlineData(SyncCategory.Shortcuts, "shortcuts")]
    [InlineData(SyncCategory.Session, "session")]
    [InlineData(SyncCategory.Addresses, "addresses")]
    [InlineData(SyncCategory.Notes, "notes")]
    [InlineData(SyncCategory.Text, "text")]
    public void TryParse_WhenIdOfCategory_ThenRoundTrips(SyncCategory expected, string id)
    {
        var parsed = SyncCategories.TryParse(id, out var category);

        Assert.True(parsed);
        Assert.Equal(expected, category);
        Assert.Equal(id, SyncCategories.Id(category));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("Session")]
    [InlineData("SESSION")]
    [InlineData(" session")]
    [InlineData("3")]
    [InlineData("sessions")]
    public void TryParse_WhenNotExactId_ThenFalse(string? id)
    {
        var parsed = SyncCategories.TryParse(id, out _);

        Assert.False(parsed);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void Id_WhenUnknownCategory_ThenThrowsFrenchMessage(int value)
    {
        var unknown = (SyncCategory)value;

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => SyncCategories.Id(unknown));

        Assert.Equal("Catégorie de synchronisation inconnue.", exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(99)]
    public void MaxPayloadBytes_WhenUnknownCategory_ThenThrowsFrenchMessage(int value)
    {
        var unknown = (SyncCategory)value;

        var exception = Assert.Throws<ArgumentOutOfRangeException>(() => SyncCategories.MaxPayloadBytes(unknown));

        Assert.Equal("Catégorie de synchronisation inconnue.", exception.Message);
    }

    [Theory]
    [InlineData(SyncCategory.Preferences, false)]
    [InlineData(SyncCategory.Shortcuts, false)]
    [InlineData(SyncCategory.Session, false)]
    [InlineData(SyncCategory.Addresses, true)]
    [InlineData(SyncCategory.Notes, true)]
    [InlineData(SyncCategory.Text, true)]
    public void DependsOnSession_WhenCategory_ThenOnlyAddressesNotesAndText(SyncCategory category, bool expected)
    {
        var dependent = SyncCategories.DependsOnSession(category);

        Assert.Equal(expected, dependent);
    }

    [Theory]
    [InlineData(SyncCategory.Preferences, 256 * 1024)]
    [InlineData(SyncCategory.Shortcuts, 256 * 1024)]
    [InlineData(SyncCategory.Session, 2 * 1024 * 1024)]
    [InlineData(SyncCategory.Addresses, 256 * 1024)]
    [InlineData(SyncCategory.Notes, 8 * 1024 * 1024)]
    [InlineData(SyncCategory.Text, 32 * 1024 * 1024)]
    public void MaxPayloadBytes_WhenCategory_ThenMatchesItsLimit(SyncCategory category, int expected)
    {
        var limit = SyncCategories.MaxPayloadBytes(category);

        Assert.Equal(expected, limit);
    }

    [Fact]
    public void SyncAccessRevokedException_WhenCreated_ThenIsSyncExceptionWithFrenchMessage()
    {
        var exception = new SyncAccessRevokedException();

        Assert.IsAssignableFrom<SyncException>(exception);
        Assert.Equal(SyncMessages.AccessRevoked, exception.Message);
    }
}
