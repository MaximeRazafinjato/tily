using System.Buffers;
using System.Globalization;
using System.Text;

namespace Tily.Core.Sync.Registry;

public static class SyncDeviceNames
{
    public const int MaxLength = 64;

    public static bool IsValid(string? name)
    {
        if (name is not { Length: > 0 and <= MaxLength } || string.IsNullOrWhiteSpace(name))
        {
            return false;
        }

        var remaining = name.AsSpan();
        while (!remaining.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(remaining, out var rune, out var consumed) != OperationStatus.Done || IsForbidden(rune))
            {
                return false;
            }

            remaining = remaining[consumed..];
        }

        return true;
    }

    public static bool AreDistinct(IEnumerable<string> names)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return names.All(seen.Add);
    }

    private static bool IsForbidden(Rune rune) => Rune.GetUnicodeCategory(rune) is
        UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator;
}
