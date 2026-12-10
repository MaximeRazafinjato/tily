using System.Buffers;
using System.Text;

namespace Tily.Core.Sync.Content;

public static class SyncNoteSanitizer
{
    public static string Clean(string? note)
    {
        var cleaned = new StringBuilder();
        var remaining = (note ?? string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).AsSpan();
        while (!remaining.IsEmpty)
        {
            var status = Rune.DecodeFromUtf16(remaining, out var rune, out var consumed);
            if (status == OperationStatus.Done && (rune.Value == '\t' || !SyncVisibleText.IsInvisible(rune)))
            {
                if (cleaned.Length + consumed > SyncSessionLimits.MaxNoteChars)
                {
                    break;
                }

                cleaned.Append(remaining[..consumed]);
            }

            remaining = remaining[consumed..];
        }

        return cleaned.ToString();
    }
}
