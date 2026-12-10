namespace Tily.Core.Sync.Crypto;

public static class SyncPassphrasePolicy
{
    public const int MinLength = 24;
    public const int MinWords = 6;
    public const int MinWordLetters = 3;
    public const int MinDistinctWords = 5;
    public const int MaxRepetitions = 2;
    public const int MinIdentityLength = 3;

    private const string Weak = "Phrase secrète trop faible : ";
    private static readonly string[] KeyboardSequences = ["azerty", "qwerty", "1234"];

    public static string? Problem(string phrase, string deviceName, string? email)
    {
        var text = phrase ?? string.Empty;
        var lower = text.ToLowerInvariant();
        var words = text
            .Split((char[])[' ', '-', '\t', '\n', '\r'], StringSplitOptions.RemoveEmptyEntries)
            .Where(word => word.Count(char.IsLetter) >= MinWordLetters)
            .Select(word => word.ToLowerInvariant())
            .ToList();

        if (text.Length < MinLength)
        {
            return Weak + $"au moins {MinLength} caractères.";
        }

        if (words.Count < MinWords)
        {
            return Weak + $"au moins {MinWords} mots de {MinWordLetters} lettres ou plus.";
        }

        if (words.Distinct(StringComparer.Ordinal).Count() < MinDistinctWords)
        {
            return Weak + $"au moins {MinDistinctWords} mots différents.";
        }

        if (words.GroupBy(word => word, StringComparer.Ordinal).Any(group => group.Count() > MaxRepetitions))
        {
            return Weak + "un même mot y est répété trop souvent.";
        }

        var compact = new string(lower.Where(character => !char.IsWhiteSpace(character) && character != '-').ToArray());
        if (KeyboardSequences.Any(sequence => compact.Contains(sequence, StringComparison.Ordinal)))
        {
            return Weak + "elle contient une suite de touches du clavier.";
        }

        if (Contains(lower, deviceName))
        {
            return Weak + "elle contient le nom du PC.";
        }

        return Contains(lower, email) || Contains(lower, email?.Split('@')[0])
            ? Weak + "elle contient votre adresse de courriel."
            : null;
    }

    private static bool Contains(string lowerPhrase, string? identity)
    {
        var trimmed = identity?.Trim().ToLowerInvariant();
        return trimmed is { Length: >= MinIdentityLength } && lowerPhrase.Contains(trimmed, StringComparison.Ordinal);
    }
}
