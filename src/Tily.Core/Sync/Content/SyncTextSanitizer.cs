using System.Buffers;
using System.Text;

namespace Tily.Core.Sync.Content;

public static class SyncTextSanitizer
{
    public const int MaxSgrLength = 64;
    public const int MaxCursorSpaces = 512;

    private const char Escape = '\x1b';
    private const char Bell = '\a';
    private const char StringTerminator = '\x9c';
    private const char ControlSequenceIntroducer = '\x9b';
    private const char OperatingSystemCommand = '\x9d';

    public static string Clean(string? text) => Run(text, _ => true)!;

    public static string? CleanWithin(string? text, int maxBytes)
    {
        var cleaned = Run(text, output => output.Length <= maxBytes);
        return cleaned is not null && Encoding.UTF8.GetByteCount(cleaned) <= maxBytes ? cleaned : null;
    }

    public static string CleanTail(string? text, int maxBytes)
    {
        var trimmed = false;
        var cleaned = Run(text, output =>
        {
            if (output.Length > 2L * maxBytes)
            {
                output.Remove(0, output.Length - maxBytes);
                trimmed = true;
            }

            return true;
        })!;
        var tail = Utf8Tail(cleaned, maxBytes);
        if (!trimmed && tail.Length == cleaned.Length)
        {
            return tail;
        }

        var lineStart = tail.IndexOf('\n');
        return lineStart >= 0 ? tail[(lineStart + 1)..] : tail;
    }

    private static string? Run(string? text, Func<StringBuilder, bool> keepGoing)
    {
        var source = text ?? string.Empty;
        var output = new StringBuilder();
        var index = 0;
        while (index < source.Length)
        {
            index = source[index] switch
            {
                Escape => ReadEscape(source, index + 1, output),
                ControlSequenceIntroducer => ReadControlSequence(source, index + 1, output),
                OperatingSystemCommand => SkipString(source, index + 1, true),
                '\x90' or '\x98' or '\x9e' or '\x9f' => SkipString(source, index + 1, false),
                _ => CopyCharacter(source, index, output)
            };
            if (!keepGoing(output))
            {
                return null;
            }
        }

        return output.ToString();
    }

    private static string Utf8Tail(string text, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(text) <= maxBytes)
        {
            return text;
        }

        var bytes = 0;
        var start = text.Length;
        while (start > 0)
        {
            var step = start > 1 && char.IsLowSurrogate(text[start - 1]) && char.IsHighSurrogate(text[start - 2]) ? 2 : 1;
            var size = Encoding.UTF8.GetByteCount(text.AsSpan(start - step, step));
            if (bytes + size > maxBytes)
            {
                break;
            }

            bytes += size;
            start -= step;
        }

        return text[start..];
    }

    private static int ReadEscape(string source, int index, StringBuilder output)
    {
        if (index >= source.Length)
        {
            return index;
        }

        switch (source[index])
        {
            case '[':
                return ReadControlSequence(source, index + 1, output);
            case ']':
                return SkipString(source, index + 1, true);
            case 'P' or 'X' or '^' or '_':
                return SkipString(source, index + 1, false);
        }

        while (index < source.Length && source[index] is >= ' ' and <= '/')
        {
            index++;
        }

        return index < source.Length && source[index] is >= '0' and <= '~' ? index + 1 : index;
    }

    private static int ReadControlSequence(string source, int index, StringBuilder output)
    {
        var parametersStart = index;
        while (index < source.Length && source[index] is >= '0' and <= '?')
        {
            index++;
        }

        var parameters = source[parametersStart..index];
        var intermediatesStart = index;
        while (index < source.Length && source[index] is >= ' ' and <= '/')
        {
            index++;
        }

        if (index >= source.Length || source[index] is not (>= '@' and <= '~'))
        {
            return index;
        }

        if (index == intermediatesStart)
        {
            Emit(parameters, source[index], output);
        }

        return index + 1;
    }

    private static void Emit(string parameters, char final, StringBuilder output)
    {
        if (final == 'm' && SyncSgr.Sanitize(parameters) is { } kept)
        {
            output.Append(Escape).Append('[').Append(kept).Append('m');
        }
        else if (final is 'C' or 'X' && CursorSpaces(parameters) is { } spaces)
        {
            output.Append(' ', spaces);
        }
    }

    private static int? CursorSpaces(string parameters)
    {
        if (parameters.Length == 0)
        {
            return 1;
        }

        if (parameters.Length > 3 || !parameters.All(char.IsAsciiDigit))
        {
            return null;
        }

        var count = int.Parse(parameters, System.Globalization.CultureInfo.InvariantCulture);
        return count switch
        {
            0 => 1,
            <= MaxCursorSpaces => count,
            _ => null
        };
    }

    private static int SkipString(string source, int index, bool endsWithBell)
    {
        while (index < source.Length)
        {
            var character = source[index];
            if ((endsWithBell && character == Bell) || character == StringTerminator)
            {
                return index + 1;
            }

            if (character == Escape)
            {
                return index + 1 < source.Length && source[index + 1] == '\\' ? index + 2 : index;
            }

            index++;
        }

        return index;
    }

    private static int CopyCharacter(string source, int index, StringBuilder output)
    {
        var status = Rune.DecodeFromUtf16(source.AsSpan(index), out var rune, out var consumed);
        if (status == OperationStatus.Done && IsKept(rune))
        {
            output.Append(source, index, consumed);
        }

        return index + consumed;
    }

    private static bool IsKept(Rune rune) => rune.Value is '\t' or '\n' or '\r' || !SyncVisibleText.IsInvisible(rune);

    private static class SyncSgr
    {
        private static readonly HashSet<int> Allowed =
        [
            0, 1, 2, 3, 4, 5, 6, 7, 9,
            21, 22, 23, 24, 25, 26, 27, 28, 29,
            30, 31, 32, 33, 34, 35, 36, 37, 39,
            40, 41, 42, 43, 44, 45, 46, 47, 49,
            53, 55, 59,
            90, 91, 92, 93, 94, 95, 96, 97,
            100, 101, 102, 103, 104, 105, 106, 107
        ];

        private const int Conceal = 8;

        private static readonly HashSet<int> ExtendedColors = [38, 48, 58];

        public static string? Sanitize(string parameters)
        {
            if (parameters.Length > MaxSgrLength || !parameters.All(character => char.IsAsciiDigit(character) || character is ';' or ':'))
            {
                return null;
            }

            if (parameters.Length == 0)
            {
                return parameters;
            }

            var tokens = parameters.Split(';');
            var kept = new List<string>();
            var index = 0;
            while (index < tokens.Length)
            {
                var consumed = UnitLength(tokens, index);
                if (consumed == 0)
                {
                    return null;
                }

                if (!IsConceal(tokens[index], consumed))
                {
                    kept.Add(string.Join(';', tokens, index, consumed));
                }

                index += consumed;
            }

            return kept.Count == 0 ? null : string.Join(';', kept);
        }

        private static int UnitLength(string[] tokens, int index)
        {
            var token = tokens[index];
            if (token.Contains(':'))
            {
                return IsValidColonForm(token.Split(':')) ? 1 : 0;
            }

            if (Number(token) is not { } value)
            {
                return 0;
            }

            if (!ExtendedColors.Contains(value))
            {
                return value == Conceal || Allowed.Contains(value) ? 1 : 0;
            }

            var mode = index + 1 < tokens.Length ? tokens[index + 1] : null;
            var length = mode switch
            {
                "5" => 3,
                "2" => 5,
                _ => 0
            };
            return length > 0 && index + length <= tokens.Length && tokens.Skip(index + 2).Take(length - 2).All(IsByte) ? length : 0;
        }

        private static bool IsConceal(string token, int consumed) => consumed == 1 && !token.Contains(':') && Number(token) == Conceal;

        private static bool IsValidColonForm(string[] parts)
        {
            var main = Number(parts[0]);
            if (main == 4)
            {
                return parts.Length == 2 && Number(parts[1]) is >= 0 and <= 5;
            }

            if (main is not { } value || !ExtendedColors.Contains(value) || parts.Length < 3)
            {
                return false;
            }

            return parts[1] switch
            {
                "5" => parts.Length == 3 && IsByte(parts[2]),
                "2" when parts.Length == 5 => parts.Skip(2).All(IsByte),
                "2" when parts.Length == 6 => (parts[2].Length == 0 || IsByte(parts[2])) && parts.Skip(3).All(IsByte),
                _ => false
            };
        }

        private static bool IsByte(string token) => Number(token) is >= 0 and <= 255 && token.Length > 0;

        private static int? Number(string token)
        {
            if (token.Length == 0)
            {
                return 0;
            }

            return token.Length <= 3 && token.All(char.IsAsciiDigit) ? int.Parse(token, System.Globalization.CultureInfo.InvariantCulture) : null;
        }
    }
}
