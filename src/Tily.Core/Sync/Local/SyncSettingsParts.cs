using System.Globalization;
using System.Text;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Local;

public sealed record SyncAccountModel(string? Email, string? Name)
{
    public const int MaxEmailLength = 320;
    public const int MaxNameLength = 200;

    public SyncAccountModel? Normalized()
    {
        var email = SyncText.Clean(Email, MaxEmailLength);
        var name = SyncText.Clean(Name, MaxNameLength);
        return email.Length == 0 && name.Length == 0 ? null : new SyncAccountModel(email.Length == 0 ? null : email, name.Length == 0 ? null : name);
    }
}

public sealed record SyncDeviceNoticeModel(string Id, string Name, string Fingerprint, SyncDeviceNoticeMethod Method, DateTimeOffset At)
{
    private const int FingerprintGroups = 8;
    private const int FingerprintGroupLength = 4;

    public bool IsValid() =>
        SyncHex.IsId(Id)
        && !string.IsNullOrEmpty(Name)
        && IsFingerprint(Fingerprint)
        && Enum.IsDefined(Method);

    private static bool IsFingerprint(string? fingerprint)
    {
        var groups = fingerprint?.Split('-');
        return groups is { Length: FingerprintGroups }
            && groups.All(group => group.Length == FingerprintGroupLength && group.All(character => char.IsAsciiDigit(character) || character is >= 'A' and <= 'F'));
    }
}

public sealed record SyncAlertModel(SyncAlertKind Kind, DateTimeOffset At)
{
    public bool IsValid() => Enum.IsDefined(Kind);
}

internal static class SyncText
{
    public static string Clean(string? text, int maxLength)
    {
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }

        var kept = new StringBuilder(text.Length);
        var remaining = text.AsSpan();
        while (!remaining.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(remaining, out var rune, out var consumed) == System.Buffers.OperationStatus.Done && IsVisible(rune))
            {
                kept.Append(remaining[..consumed]);
            }

            remaining = remaining[consumed..];
        }

        return Truncate(kept.ToString().Trim(), maxLength);
    }

    private static bool IsVisible(Rune rune) =>
        rune.Value != 0xFEFF
        && Rune.GetUnicodeCategory(rune) is not (UnicodeCategory.Control or UnicodeCategory.Format or UnicodeCategory.LineSeparator or UnicodeCategory.ParagraphSeparator or UnicodeCategory.Surrogate);

    private static string Truncate(string text, int maxLength)
    {
        if (text.Length <= maxLength)
        {
            return text;
        }

        var length = 0;
        var elements = StringInfo.GetTextElementEnumerator(text);
        while (elements.MoveNext() && length + elements.GetTextElement().Length <= maxLength)
        {
            length += elements.GetTextElement().Length;
        }

        return text[..length].TrimEnd();
    }
}
