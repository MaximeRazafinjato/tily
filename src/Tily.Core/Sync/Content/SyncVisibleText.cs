using System.Buffers;
using System.Globalization;
using System.Text;

namespace Tily.Core.Sync.Content;

public static class SyncVisibleText
{
    public const string Ellipsis = "…";
    public const string Tab = "→";

    public static string Of(string? text, int max)
    {
        var shown = new StringBuilder();
        var remaining = (text ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).AsSpan();
        while (!remaining.IsEmpty)
        {
            var status = Rune.DecodeFromUtf16(remaining, out var rune, out var consumed);
            var piece = status == OperationStatus.Done ? PieceOf(rune, remaining[..consumed]) : CodePoint(remaining[0]);
            if (shown.Length + piece.Length > max)
            {
                return shown.Append(Ellipsis).ToString();
            }

            shown.Append(piece);
            remaining = remaining[consumed..];
        }

        return shown.ToString();
    }

    public static bool IsInvisible(Rune rune) =>
        rune.Value != '\n' && Rune.GetUnicodeCategory(rune) is UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;

    private static string PieceOf(Rune rune, ReadOnlySpan<char> source) => rune.Value switch
    {
        '\t' => Tab,
        _ when IsInvisible(rune) => CodePoint(rune.Value),
        _ => source.ToString()
    };

    private static string CodePoint(int value) => $"⟨U+{value:X4}⟩";
}
