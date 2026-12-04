using System.Text;
using System.Text.RegularExpressions;
using Tily.Core.Mcp;

namespace Tily.Core.Worktrees;

public static partial class ClaudeLaunchCommand
{
    public const int PromptMaxLength = 4000;

    private const string Executable = "claude";
    private const string EndOfOptions = " --";
    private static readonly char[] PowerShellQuotes = ['\'', '‘', '’', '‚', '‛'];

    public static string? For(bool requested, string? prompt)
    {
        if (!requested)
        {
            return null;
        }

        var text = Flatten(prompt);
        if (text.Length == 0)
        {
            return ClaudeCli.WithTily(Executable);
        }

        if (text.Length > PromptMaxLength)
        {
            throw new WorktreeException($"Le texte pour Claude Code dépasse {PromptMaxLength} caractères.", WorktreeSteps.Verification);
        }

        var quoted = $"'{DoublePowerShellQuotes(EscapeNativeArgument(text))}'";
        if (!text.StartsWith('-'))
        {
            return ClaudeCli.WithTily($"{Executable} {quoted}");
        }

        return ClaudeCli.Option() is { } option ? $"{Executable} {option}{EndOfOptions} {quoted}" : $"{Executable}{EndOfOptions} {quoted}";
    }

    private static string Flatten(string? prompt) =>
        string.Concat(Whitespace().Replace(prompt ?? string.Empty, " ").Trim().Where(character => !char.IsControl(character)));

    private static string EscapeNativeArgument(string text)
    {
        var escaped = new StringBuilder();
        var backslashes = 0;
        foreach (var character in text)
        {
            if (character == '\\')
            {
                backslashes++;
                continue;
            }

            escaped.Append('\\', character == '"' ? backslashes * 2 + 1 : backslashes).Append(character);
            backslashes = 0;
        }

        return escaped.Append('\\', text.Contains(' ') ? backslashes * 2 : backslashes).ToString();
    }

    private static string DoublePowerShellQuotes(string text) =>
        string.Concat(text.Select(character => PowerShellQuotes.Contains(character) ? $"{character}{character}" : character.ToString()));

    [GeneratedRegex(@"\s+")]
    private static partial Regex Whitespace();
}
