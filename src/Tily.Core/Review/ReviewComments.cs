using System.Text;

namespace Tily.Core.Review;

public static class ReviewComments
{
    public const int MaxLength = 4000;
    public const int MaxAnchorLines = 6;

    private const string EmptyComment = "Remarque vide : écrivez ce que Claude doit changer.";
    private const string TooLong = "Remarque trop longue : 4 000 caractères au plus.";
    private const string InvalidRange = "Lignes de la remarque invalides.";
    private const string NothingToSend = "Aucune remarque en brouillon à envoyer.";

    public static string RequireText(string? text)
    {
        var body = text?.Trim() ?? string.Empty;
        return body.Length == 0 ? throw new ReviewException(EmptyComment) : body.Length > MaxLength ? throw new ReviewException(TooLong) : body;
    }

    public static (int Line, int EndLine) RequireRange(int line, int endLine)
    {
        var last = endLine == 0 ? line : endLine;
        return line < 1 || last < line ? throw new ReviewException(InvalidRange) : (line, last);
    }

    public static IReadOnlyList<string> AnchorOf(string root, string path, int line, int endLine)
    {
        var file = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        if (!File.Exists(file))
        {
            return [];
        }

        var lines = File.ReadAllLines(file);
        return lines.Skip(line - 1).Take(Math.Min(endLine - line + 1, MaxAnchorLines)).ToList();
    }

    public static ReviewMessageModel Compose(ReviewSummaryModel summary)
    {
        var drafts = summary.Comments.Where(comment => comment.Status == ReviewCommentStatus.Draft).OrderBy(comment => comment.Path, StringComparer.OrdinalIgnoreCase).ThenBy(comment => comment.Line).ToList();
        if (drafts.Count == 0)
        {
            throw new ReviewException(NothingToSend);
        }

        var branch = summary.Branch is { } name ? $"la branche {name}" : "la copie de travail";
        var builder = new StringBuilder($"Remarques de revue sur {branch} ({summary.Root}), {drafts.Count} {(drafts.Count == 1 ? "remarque" : "remarques")} :\n");
        foreach (var (comment, index) in drafts.Select((comment, index) => (comment, index + 1)))
        {
            var lines = comment.EndLine > comment.Line ? $"lignes {comment.Line} à {comment.EndLine}" : $"ligne {comment.Line}";
            builder.Append('\n').Append(index).Append(". ").Append(comment.Path).Append(", ").Append(lines).Append(" :\n");
            foreach (var anchor in comment.Anchor)
            {
                builder.Append("   > ").Append(anchor.TrimEnd()).Append('\n');
            }

            foreach (var line in comment.Text.Split('\n'))
            {
                builder.Append("   ").Append(line.TrimEnd('\r')).Append('\n');
            }
        }

        builder.Append("\nTraite chaque remarque, puis dis pour chacune ce que tu as fait.");
        return new ReviewMessageModel(builder.ToString(), drafts.Select(comment => comment.Id).ToList(), summary.To);
    }
}
