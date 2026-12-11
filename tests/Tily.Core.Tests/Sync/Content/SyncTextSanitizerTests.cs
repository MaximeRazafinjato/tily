using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncTextSanitizerTests
{
    [Theory]
    [InlineData("a\u001b]52;c;?\u0007b", "ab")]
    [InlineData("a\u001b]52;c;Y2FsYw==\u001b\\b", "ab")]
    [InlineData("a\u009d52;c;?\u0007b", "ab")]
    [InlineData("a\u009d52;c;?\u009cb", "ab")]
    [InlineData("a\u001b]6973;exec;calc.exe\u0007b", "ab")]
    [InlineData("a\u001b]7;file://hote/C:/x\u0007b", "ab")]
    [InlineData("a\u001b]8;;https://piege.example\u0007lien\u001b]8;;\u0007b", "alienb")]
    [InlineData("a\u001b[?1049hb", "ab")]
    [InlineData("a\u001b[201~b", "ab")]
    [InlineData("a\u001b[2Jb", "ab")]
    [InlineData("a\u001bPq#0;2;0;0;0\u001b\\b", "ab")]
    [InlineData("a\u001b_payload\u001b\\b", "ab")]
    [InlineData("a\u001bcb", "ab")]
    [InlineData("a\u001b(Bb", "ab")]
    [InlineData("a\u001b", "a")]
    [InlineData("a\u009b2Jb", "ab")]
    [InlineData("a\u001b]52;c;?", "a")]
    public void Clean_WhenControlSequence_ThenRemovedWithPayload(string text, string expected)
    {
        Assert.Equal(expected, SyncTextSanitizer.Clean(text));
    }

    [Theory]
    [InlineData("\u001b[1mgras\u001b[0m", "\u001b[1mgras\u001b[0m")]
    [InlineData("\u001b[30;40mcouleur", "\u001b[30;40mcouleur")]
    [InlineData("\u001b[38;5;8mindice", "\u001b[38;5;8mindice")]
    [InlineData("\u001b[38;2;255;0;0mrvb", "\u001b[38;2;255;0;0mrvb")]
    [InlineData("\u001b[38:2::255:0:0mrvb", "\u001b[38:2::255:0:0mrvb")]
    [InlineData("\u001b[4:3msouligné", "\u001b[4:3msouligné")]
    [InlineData("\u001b[mreset", "\u001b[mreset")]
    [InlineData("\u001b[1;8;31mcaché", "\u001b[1;31mcaché")]
    [InlineData("\u001b[08mcaché", "caché")]
    [InlineData("\u001b[8mcaché", "caché")]
    [InlineData("\u001b[38;5;300mhors", "hors")]
    [InlineData("\u001b[38;9;1mhors", "hors")]
    [InlineData("\u001b[1;66mhors", "hors")]
    [InlineData("\u001b[1 mhors", "hors")]
    public void Clean_WhenSelectGraphicRendition_ThenColorsKeptAndConcealRemoved(string text, string expected)
    {
        Assert.Equal(expected, SyncTextSanitizer.Clean(text));
    }

    [Fact]
    public void Clean_WhenSelectGraphicRenditionTooLong_ThenRemoved()
    {
        var parameters = string.Join(';', Enumerable.Repeat("1", 40));

        Assert.Equal("x", SyncTextSanitizer.Clean($"\u001b[{parameters}mx"));
    }

    [Theory]
    [InlineData("a\u001b[3Cb", "a   b")]
    [InlineData("a\u001b[Cb", "a b")]
    [InlineData("a\u001b[2Xb", "a  b")]
    [InlineData("a\u001b[513Cb", "ab")]
    public void Clean_WhenCursorForwardOrErase_ThenSpaces(string text, string expected)
    {
        Assert.Equal(expected, SyncTextSanitizer.Clean(text));
    }

    [Theory]
    [InlineData("ligne\r\nsuite\ttab", "ligne\r\nsuite\ttab")]
    [InlineData("a\u0007b\u0008c\u007fd", "abcd")]
    [InlineData("a\u0085b\u0090c", "ab")]
    [InlineData("a\u202Eb\u2066c\u200Bd\uFEFFe\u061Cf", "abcdef")]
    [InlineData("é😀", "é😀")]
    public void Clean_WhenCharacters_ThenOnlyPrintableAndLineControlsKept(string text, string expected)
    {
        Assert.Equal(expected, SyncTextSanitizer.Clean(text));
    }

    [Fact]
    public void Clean_WhenLoneSurrogate_ThenRemoved()
    {
        Assert.Equal("ab", SyncTextSanitizer.Clean("a\uD800b"));
    }

    [Fact]
    public void CleanWithin_WhenCursorForwardExpandsAboveLimit_ThenRefused()
    {
        var text = string.Concat(Enumerable.Repeat("\u001b[512C", 10));

        Assert.Null(SyncTextSanitizer.CleanWithin(text, 4096));
    }

    [Fact]
    public void CleanWithin_WhenWithinLimit_ThenSameAsClean()
    {
        var text = "a\u001b[3Cb\u001b[1mc";

        Assert.Equal(SyncTextSanitizer.Clean(text), SyncTextSanitizer.CleanWithin(text, 4096));
    }

    [Fact]
    public void CleanTail_WhenExpandedAboveLimit_ThenLastWholeLinesWithinLimit()
    {
        var text = string.Concat(Enumerable.Repeat("ab\u001b[1m\u001b[512C\n", 100)) + "fin";

        var tail = SyncTextSanitizer.CleanTail(text, 4096);

        Assert.Equal(
            (true, true, true),
            (System.Text.Encoding.UTF8.GetByteCount(tail) <= 4096, tail.StartsWith("ab\u001b[1m", StringComparison.Ordinal), tail.EndsWith("\nfin", StringComparison.Ordinal)));
    }
}
