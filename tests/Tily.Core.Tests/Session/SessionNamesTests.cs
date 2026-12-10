using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class SessionNamesTests
{
    [Theory]
    [InlineData("")]
    [InlineData("Client A")]
    [InlineData("Équipe 😀 web")]
    public void IsValid_WhenVisibleName_ThenTrue(string name)
    {
        var valid = SessionNames.IsValid(name);

        Assert.True(valid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("ligne\nsuivante")]
    [InlineData("retour\r")]
    [InlineData("cloche\u0007")]
    [InlineData("c1\u009d")]
    [InlineData("inverse\u202Etxt")]
    [InlineData("isole\u2066")]
    [InlineData("invisible\u200B")]
    [InlineData("liant\u200D")]
    [InlineData("marque\uFEFF")]
    [InlineData("ligne\u2028")]
    [InlineData("paragraphe\u2029")]
    public void IsValid_WhenForbiddenCharacter_ThenFalse(string? name)
    {
        var valid = SessionNames.IsValid(name);

        Assert.False(valid);
    }

    [Fact]
    public void IsValid_WhenLoneHighSurrogate_ThenFalse()
    {
        var name = "seul" + '\uD83D';

        var valid = SessionNames.IsValid(name);

        Assert.False(valid);
    }

    [Fact]
    public void IsValid_WhenLoneLowSurrogate_ThenFalse()
    {
        var name = "seul" + '\uDE00' + "suite";

        var valid = SessionNames.IsValid(name);

        Assert.False(valid);
    }

    [Fact]
    public void IsValid_WhenHundredCharacters_ThenTrue()
    {
        var name = new string('a', SessionNames.MaxLength);

        var valid = SessionNames.IsValid(name);

        Assert.True(valid);
    }

    [Fact]
    public void IsValid_WhenHundredOneCharacters_ThenFalse()
    {
        var name = new string('a', SessionNames.MaxLength + 1);

        var valid = SessionNames.IsValid(name);

        Assert.False(valid);
    }

    [Fact]
    public void Clean_WhenNull_ThenEmpty()
    {
        var cleaned = SessionNames.Clean(null);

        Assert.Equal(string.Empty, cleaned);
    }

    [Fact]
    public void Clean_WhenInvisibleCharacters_ThenRemovesThem()
    {
        var cleaned = SessionNames.Clean("Cl\u202Eient\n A\u200B\uFEFF\u2028" + '\uD83D');

        Assert.Equal("Client A", cleaned);
    }

    [Fact]
    public void Clean_WhenTooLong_ThenTruncatesToMaximum()
    {
        var cleaned = SessionNames.Clean(new string('a', SessionNames.MaxLength + 20));

        Assert.Equal(new string('a', SessionNames.MaxLength), cleaned);
    }

    [Fact]
    public void Clean_WhenCutFallsInsideSurrogatePair_ThenKeepsThePairOut()
    {
        var name = new string('a', SessionNames.MaxLength - 1) + "😀";

        var cleaned = SessionNames.Clean(name);

        Assert.Equal(new string('a', SessionNames.MaxLength - 1), cleaned);
    }

    [Fact]
    public void Clean_WhenCutFallsInsideGrapheme_ThenKeepsTheGraphemeOut()
    {
        var name = new string('a', SessionNames.MaxLength - 1) + "e\u0301";

        var cleaned = SessionNames.Clean(name);

        Assert.Equal(new string('a', SessionNames.MaxLength - 1), cleaned);
    }

    [Fact]
    public void Clean_WhenValidName_ThenUnchanged()
    {
        var cleaned = SessionNames.Clean("Équipe 😀 web");

        Assert.Equal("Équipe 😀 web", cleaned);
    }
}
