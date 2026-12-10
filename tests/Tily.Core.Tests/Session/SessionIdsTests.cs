using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class SessionIdsTests
{
    [Fact]
    public void IsValid_WhenGeneratedId_ThenTrue()
    {
        var id = SessionFactory.NewId();

        var valid = SessionIds.IsValid(id);

        Assert.True(valid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("pane\0GIT_CONFIG_COUNT=1")]
    [InlineData("..\\..\\..\\..\\.claude")]
    [InlineData("C:\\Users\\moi\\.claude")]
    [InlineData("pane:flux")]
    [InlineData("pane id")]
    [InlineData("pané")]
    public void IsValid_WhenForbiddenCharacter_ThenFalse(string? id)
    {
        var valid = SessionIds.IsValid(id);

        Assert.False(valid);
    }

    [Fact]
    public void IsValid_WhenSixtyFourCharacters_ThenTrue()
    {
        var id = new string('a', 64);

        var valid = SessionIds.IsValid(id);

        Assert.True(valid);
    }

    [Fact]
    public void IsValid_WhenSixtyFiveCharacters_ThenFalse()
    {
        var id = new string('a', 65);

        var valid = SessionIds.IsValid(id);

        Assert.False(valid);
    }

    [Fact]
    public void IsValid_WhenLongerThanMaximum_ThenFalse()
    {
        var id = new string('a', SessionIds.MaxLength + 1);

        var valid = SessionIds.IsValid(id);

        Assert.False(valid);
    }

    [Fact]
    public void Require_WhenInvalid_ThenThrowsInFrench()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => SessionIds.Require("..\\victime"));

        Assert.Equal("Identifiant de pane invalide.", exception.Message);
    }
}
