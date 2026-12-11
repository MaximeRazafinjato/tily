using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncVisibleTextTests
{
    [Theory]
    [InlineData("a\tb", "a→b")]
    [InlineData("a\u202Eb", "a⟨U+202E⟩b")]
    [InlineData("a\u200Bb", "a⟨U+200B⟩b")]
    [InlineData("a\u001bb", "a⟨U+001B⟩b")]
    [InlineData("a\u009db", "a⟨U+009D⟩b")]
    [InlineData("a\rb", "a⟨U+000D⟩b")]
    [InlineData("a\r\nb", "a\nb")]
    [InlineData("é😀", "é😀")]
    [InlineData(null, "")]
    public void Of_WhenInvisibleCharacters_ThenShownAsCodePoints(string? text, string expected)
    {
        Assert.Equal(expected, SyncVisibleText.Of(text, 100));
    }

    [Theory]
    [InlineData("abcdef", 3, "abc…")]
    [InlineData("abc", 3, "abc")]
    [InlineData("ab\u202E", 4, "ab…")]
    [InlineData("a😀", 2, "a…")]
    public void Of_WhenLongerThanMax_ThenTruncatedWithoutSplittingPieces(string text, int max, string expected)
    {
        Assert.Equal(expected, SyncVisibleText.Of(text, max));
    }

    [Fact]
    public void Of_WhenLoneSurrogate_ThenShownAsCodePoint()
    {
        Assert.Equal("a⟨U+D800⟩b", SyncVisibleText.Of("a\uD800b", 100));
    }
}
