using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncNoteSanitizerTests
{
    [Theory]
    [InlineData("ligne\r\nsuite", "ligne\nsuite")]
    [InlineData("a\tb\nc", "a\tb\nc")]
    [InlineData("a\u001b[31mb", "a[31mb")]
    [InlineData("a\rb\u0000c\u007fd\u009be", "abcde")]
    [InlineData("a\u202Eb\u2067c\u200Dd\u2060e\uFEFFf", "abcdef")]
    [InlineData("a\u2028b\u2029c", "abc")]
    [InlineData(null, "")]
    public void Clean_WhenControlBidiOrZeroWidth_ThenRemoved(string? note, string expected)
    {
        Assert.Equal(expected, SyncNoteSanitizer.Clean(note));
    }

    [Fact]
    public void Clean_WhenLongerThanMax_ThenTruncatedWithoutSplittingSurrogates()
    {
        var note = new string('a', SyncSessionLimits.MaxNoteChars - 1) + "😀";

        Assert.Equal(SyncSessionLimits.MaxNoteChars - 1, SyncNoteSanitizer.Clean(note).Length);
    }

    [Fact]
    public void Clean_WhenLoneSurrogate_ThenRemoved()
    {
        Assert.Equal("ab", SyncNoteSanitizer.Clean("a\uDC00b"));
    }
}
