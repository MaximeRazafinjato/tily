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
    private const string EmptyReply = "Réponse vide : dites ce que vous avez fait pour cette remarque.";
    public const string ReplyTool = "tily_review_reply";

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

    public static string RequireReply(string? reply)
    {
        var body = reply?.Trim() ?? string.Empty;
        return body.Length == 0 ? throw new ReviewException(EmptyReply) : body.Length > MaxLength ? throw new ReviewException(TooLong) : body;
    }

    public static IReadOnlyList<string> AnchorOf(string root, string path, int line, int endLine) =>
        LinesOf(root, path) is { } lines ? AnchorOfLines(lines, line, endLine) : [];

    public static IReadOnlyList<string> AnchorOfLines(string[] lines, int line, int endLine) =>
        lines.Skip(line - 1).Take(Math.Min(endLine - line + 1, MaxAnchorLines)).ToList();

    public static ReviewCommentModel Follow(ReviewCommentModel comment, string root)
    {
        var relocated = comment.Anchor.Count > 0 && LinesOf(root, comment.Path) is { } lines ? Relocated(comment, lines) : null;
        var fate = comment.Status switch
        {
            ReviewCommentStatus.Sent when comment.Reply is not null => ReviewCommentFate.Answered,
            ReviewCommentStatus.Sent => relocated is null ? ReviewCommentFate.Changed : ReviewCommentFate.Untouched,
            _ => ReviewCommentFate.None
        };
        return (relocated ?? comment) with { Fate = fate };
    }

    private static string[]? LinesOf(string root, string path)
    {
        var file = Path.Combine(root, path.Replace('/', Path.DirectorySeparatorChar));
        return File.Exists(file) ? File.ReadAllLines(file) : null;
    }

    private static ReviewCommentModel? Relocated(ReviewCommentModel comment, string[] lines)
    {
        var origin = comment.Line - 1;
        var best = -1;
        for (var start = 0; start + comment.Anchor.Count <= lines.Length; start++)
        {
            if (Matches(lines, start, comment.Anchor) && (best < 0 || Math.Abs(start - origin) < Math.Abs(best - origin)))
            {
                best = start;
            }
        }

        var shift = best - origin;
        return best < 0 ? null : comment with { Line = comment.Line + shift, EndLine = comment.EndLine + shift };
    }

    private static bool Matches(string[] lines, int start, IReadOnlyList<string> anchor) =>
        anchor.Select((line, offset) => string.Equals(lines[start + offset].TrimEnd(), line.TrimEnd(), StringComparison.Ordinal)).All(same => same);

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
            builder.Append('\n').Append(index).Append(". ").Append(comment.Path).Append(", ").Append(lines).Append(" (remarque ").Append(comment.Id).Append(") :\n");
            foreach (var anchor in comment.Anchor)
            {
                builder.Append("   > ").Append(anchor.TrimEnd()).Append('\n');
            }

            foreach (var line in comment.Text.Split('\n'))
            {
                builder.Append("   ").Append(line.TrimEnd('\r')).Append('\n');
            }
        }

        builder.Append($"\nTraite chaque remarque. Pour chacune, dis ce que tu as fait par l’outil {ReplyTool} avec son identifiant, ou ici s’il n’est pas disponible.");
        return new ReviewMessageModel(builder.ToString(), drafts.Select(comment => comment.Id).ToList(), summary.To);
    }
}
