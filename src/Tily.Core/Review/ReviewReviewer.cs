using Tily.Core.ClaudeStream;
using Tily.Core.Mcp;

namespace Tily.Core.Review;

public sealed record ReviewReviewerModel(string Command, string Prompt, string Label);

public static class ReviewReviewer
{
    public const string Label = "Relecteur";
    public const string InstructionsFile = ".tily/relecteur.md";
    public const int MaxSuggestions = 10;

    private const int MaxInstructions = 4000;

    public static string Command => ClaudeCli.WithTily(BaseCommand);

    private static string BaseCommand =>
        $"claude --permission-mode {ClaudeChatProfiles.Mode} --allowedTools {string.Join(' ', ClaudeChatProfiles.ReviewerTools.Select(tool => $"\"{tool}\""))}";

    public static ReviewReviewerModel For(ReviewSummaryModel summary) => new(Command, Prompt(summary, InstructionsOf(summary.Root)), Label);

    public static string Prompt(ReviewSummaryModel summary, string? instructions)
    {
        var branch = summary.Branch ?? "HEAD détachée";
        var range = summary.Scope == ReviewScope.Turn ? $"{branch}, {summary.BaseLabel}" : $"{branch} → {summary.BaseLabel}";
        var lines = new List<string>
        {
            $"Vous êtes le relecteur Claude de Tily. Relisez ce que l’utilisateur relit dans sa revue ({range}) : git diff {summary.From} {summary.To} (git diff --stat {summary.From} {summary.To} pour la liste des fichiers).",
            "Ne modifiez aucun fichier : vous lisez le code et git, rien d’autre.",
            "Pour chaque vrai problème (bug, cas oublié, incohérence, risque pour la sécurité ou les données), proposez une suggestion avec l’outil tily_review_suggest : fichier relatif à la racine du dépôt, ligne (et dernière ligne) dans la nouvelle version, texte court et concret qui dit le problème et la correction.",
            $"Au plus {MaxSuggestions} suggestions, les plus importantes d’abord. Pas de remarque de style, pas de compliment, rien d’incertain.",
            "L’utilisateur garde ou écarte chaque suggestion dans sa revue. Terminez par une ligne : « Relecture terminée : n suggestions. »"
        };
        if (!string.IsNullOrWhiteSpace(instructions))
        {
            lines.Add($"Consignes du projet ({InstructionsFile}) :");
            lines.Add(instructions.Trim());
        }

        return string.Join("\n", lines);
    }

    private static string? InstructionsOf(string root)
    {
        var file = Path.Combine(root, ".tily", "relecteur.md");
        if (!File.Exists(file))
        {
            return null;
        }

        var text = File.ReadAllText(file);
        return text.Length > MaxInstructions ? text[..MaxInstructions] : text;
    }
}
