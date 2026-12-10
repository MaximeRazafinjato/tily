using System.Buffers;
using System.Text;

namespace Tily.Core.Sync.Content;

public static class SyncPathPolicy
{
    public const int MaxLength = 1024;
    public const int ShownLength = 12;
    public const string InvalidReason = "chemin invalide";
    public const string NetworkReason = "chemin réseau";
    public const string NotFixedReason = "lecteur non fixe";
    public const string OutsideRootsReason = "hors des racines de projets";
    public const string ExcludedReason = "dossier exclu";
    public const string MissingReason = "dossier introuvable";

    private const int RootLength = 3;
    private const string ForbiddenCharacters = "*?\"<>|/";
    private static readonly HashSet<string> DeviceNames = new(
        ["CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$", .. Enumerable.Range(0, 10).SelectMany(digit => new[] { $"COM{digit}", $"LPT{digit}" })],
        StringComparer.OrdinalIgnoreCase);

    public static SyncPathDecisionModel Check(string? received, SyncPathContextModel context)
    {
        var path = received ?? string.Empty;
        var reason = RefusalOf(path, context) ?? (context.Exists(path) ? null : MissingReason);
        return reason is null ? SyncPathDecisionModel.Accept(path) : SyncPathDecisionModel.Refuse(context.Home, reason, SyncVisibleText.Of(path, ShownLength));
    }

    public static bool IsShareable(string path, SyncPathContextModel context) => RefusalOf(path, context) is null;

    public static bool IsLexicallySafe(string? path)
    {
        if (path is not { Length: >= RootLength and <= MaxLength } || !char.IsAsciiLetter(path[0]) || path[1] != ':' || path[2] != '\\')
        {
            return false;
        }

        if (!HasOnlyAllowedCharacters(path))
        {
            return false;
        }

        return path.Length == RootLength || path[RootLength..].Split('\\').All(IsSafeSegment);
    }

    internal static string Normalize(string folder)
    {
        var normalized = folder.Trim().Replace('/', '\\');
        return normalized.Length > RootLength ? normalized.TrimEnd('\\') : normalized;
    }

    private static string? RefusalOf(string path, SyncPathContextModel context)
    {
        if (path.StartsWith(@"\\", StringComparison.Ordinal) || path.StartsWith("//", StringComparison.Ordinal))
        {
            return NetworkReason;
        }

        if (!IsLexicallySafe(path))
        {
            return InvalidReason;
        }

        if (!context.IsFixedDrive(char.ToUpperInvariant(path[0]) + path[1..RootLength]))
        {
            return NotFixedReason;
        }

        if (!string.Equals(path, Normalize(context.Home), StringComparison.OrdinalIgnoreCase) && !SafeFolders(context.Roots.Concat(context.Approved)).Any(folder => IsUnder(path, folder)))
        {
            return OutsideRootsReason;
        }

        return SafeFolders(context.Excluded).Any(folder => IsUnder(path, folder)) ? ExcludedReason : null;
    }

    private static IEnumerable<string> SafeFolders(IEnumerable<string> folders) =>
        folders.Where(folder => !string.IsNullOrWhiteSpace(folder)).Select(Normalize).Where(IsLexicallySafe);

    private static bool IsUnder(string path, string folder)
    {
        var prefix = folder.EndsWith('\\') ? folder : folder + '\\';
        return string.Equals(path, folder, StringComparison.OrdinalIgnoreCase) || path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
    }

    private static bool HasOnlyAllowedCharacters(string path)
    {
        var remaining = path.AsSpan();
        var index = 0;
        while (!remaining.IsEmpty)
        {
            if (Rune.DecodeFromUtf16(remaining, out var rune, out var consumed) != OperationStatus.Done || SyncVisibleText.IsInvisible(rune) || rune.Value == '\n')
            {
                return false;
            }

            if (ForbiddenCharacters.Contains(remaining[0]) || (remaining[0] == ':' && index != 1))
            {
                return false;
            }

            remaining = remaining[consumed..];
            index += consumed;
        }

        return true;
    }

    private static bool IsSafeSegment(string segment) =>
        segment.Length > 0
        && segment is not ("." or "..")
        && !segment.EndsWith(' ')
        && !segment.EndsWith('.')
        && !IsShortNameAlias(segment)
        && !DeviceNames.Contains(segment.Split('.')[0].TrimEnd(' '));

    private static bool IsShortNameAlias(string segment)
    {
        var tilde = segment.IndexOf('~');
        return tilde >= 0 && tilde + 1 < segment.Length && char.IsAsciiDigit(segment[tilde + 1]);
    }
}
