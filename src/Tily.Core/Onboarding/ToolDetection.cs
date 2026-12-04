using Tily.Core.Context;
using Tily.Core.Forge;

namespace Tily.Core.Onboarding;

public sealed record ToolStatusModel(string Id, string Label, bool Found, string Hint);

public static class ToolDetection
{
    public static IReadOnlyList<ToolStatusModel> Detect(string editorCommand) => Detect(editorCommand, CommandLocator.Exists, ForgeCliRunner.Locate, File.Exists);

    public static IReadOnlyList<ToolStatusModel> Detect(string editorCommand, Func<string, bool> onPath, Func<ForgeKind, string?> forgeCli, Func<string, bool> fileExists)
    {
        var gitForWindows = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Git", "cmd", "git.exe");
        var editor = FirstWord(editorCommand);
        return
        [
            new("git", "Git", onPath("git") || fileExists(gitForWindows), "winget install Git.Git"),
            new("claude", "Claude Code", onPath("claude"), "irm https://claude.ai/install.ps1 | iex"),
            new("editor", $"Éditeur ({editor})", editor.Length > 0 && onPath(editor), "Paramètres › Éditeur"),
            new("gh", "GitHub CLI (gh)", forgeCli(ForgeKind.GitHub) is not null, "winget install GitHub.cli, puis gh auth login"),
            new("glab", "GitLab CLI (glab)", forgeCli(ForgeKind.GitLab) is not null, "winget install GLab.GLab, puis glab auth login")
        ];
    }

    private static string FirstWord(string command)
    {
        var text = command.Trim();
        if (text.StartsWith('"'))
        {
            var end = text.IndexOf('"', 1);
            return end > 0 ? text[1..end] : text.Trim('"');
        }

        var space = text.IndexOf(' ');
        return space > 0 ? text[..space] : text;
    }
}
