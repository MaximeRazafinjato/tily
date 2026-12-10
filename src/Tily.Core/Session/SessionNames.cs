using System.Buffers;
using System.Globalization;
using System.Text;

namespace Tily.Core.Session;

public static class SessionNames
{
    public const int MaxLength = 100;

    public static bool IsValid(string? name) =>
        name is { Length: <= MaxLength } && Allowed(name).Length == name.Length;

    public static string Clean(string? name)
    {
        var allowed = Allowed(name ?? string.Empty);
        var cleaned = new StringBuilder(Math.Min(allowed.Length, MaxLength));
        var elements = StringInfo.GetTextElementEnumerator(allowed);
        while (elements.MoveNext())
        {
            var element = elements.GetTextElement();
            if (cleaned.Length + element.Length > MaxLength)
            {
                break;
            }

            cleaned.Append(element);
        }

        return cleaned.ToString();
    }

    internal static string Allowed(string name)
    {
        var allowed = new StringBuilder(name.Length);
        var remaining = name.AsSpan();
        while (!remaining.IsEmpty)
        {
            var status = Rune.DecodeFromUtf16(remaining, out var rune, out var consumed);
            if (status == OperationStatus.Done && !IsForbidden(rune))
            {
                allowed.Append(remaining[..consumed]);
            }

            remaining = remaining[consumed..];
        }

        return allowed.ToString();
    }

    private static bool IsForbidden(Rune rune) => Rune.GetUnicodeCategory(rune) is
        UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
