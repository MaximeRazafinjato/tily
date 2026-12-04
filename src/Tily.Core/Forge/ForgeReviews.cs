using System.Globalization;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Tily.Core.Forge;

[JsonConverter(typeof(JsonStringEnumConverter<ForgeReviewVerdict>))]
public enum ForgeReviewVerdict
{
    [JsonStringEnumMemberName("comment")] Comment,
    [JsonStringEnumMemberName("requestChanges")] RequestChanges,
    [JsonStringEnumMemberName("approve")] Approve
}

public sealed record ForgeReviewCommentModel(string Path, string? OldPath, int Line, int EndLine, int? OldLine, string Text);

public sealed record ForgeReviewRequestModel(ForgeReviewVerdict Verdict, string Body, string Base, string Head, IReadOnlyList<ForgeReviewCommentModel> Comments);

public sealed class ForgeReviews(IForgeCommandRunner runner)
{
    public const int MaxBodyChars = 10000;
    public const int MaxComments = 50;

    public void Publish(ForgeRemoteModel remote, string directory, int number, ForgeReviewRequestModel? review)
    {
        var request = Validate(number, review);
        if (remote.Kind == ForgeKind.GitHub)
        {
            PublishOnGitHub(remote, directory, number, request);
        }
        else
        {
            PublishOnGitLab(remote, directory, number, request);
        }
    }

    private static ForgeReviewRequestModel Validate(int number, ForgeReviewRequestModel? review)
    {
        if (number <= 0)
        {
            throw new ForgeException("Numéro de MR invalide.");
        }

        if (review is null || !IsSha(review.Head) || !IsSha(review.Base))
        {
            throw new ForgeException("Revue à publier invalide : relisez la MR.");
        }

        var body = review.Body?.Trim() ?? string.Empty;
        if (body.Length > MaxBodyChars)
        {
            throw new ForgeException($"Le message de la revue dépasse {MaxBodyChars} caractères.");
        }

        if (review.Comments.Count > MaxComments)
        {
            throw new ForgeException($"{MaxComments} remarques au plus par publication.");
        }

        if (review.Comments.Any(comment => string.IsNullOrWhiteSpace(comment.Text) || comment.Line <= 0 || comment.EndLine < comment.Line || string.IsNullOrWhiteSpace(comment.Path)))
        {
            throw new ForgeException("Une remarque à publier est vide ou mal placée.");
        }

        if (review.Verdict == ForgeReviewVerdict.RequestChanges && body.Length == 0)
        {
            throw new ForgeException("Expliquez en quelques mots les modifications demandées.");
        }

        if (review.Verdict == ForgeReviewVerdict.Comment && body.Length == 0 && review.Comments.Count == 0)
        {
            throw new ForgeException("Rien à publier : écrivez un message ou ajoutez des remarques.");
        }

        return review with { Body = body };
    }

    private void PublishOnGitHub(ForgeRemoteModel remote, string directory, int number, ForgeReviewRequestModel review)
    {
        var comments = new JsonArray();
        foreach (var comment in review.Comments)
        {
            var item = new JsonObject { ["path"] = comment.Path, ["body"] = comment.Text, ["line"] = comment.EndLine, ["side"] = "RIGHT" };
            if (comment.Line < comment.EndLine)
            {
                item["start_line"] = comment.Line;
                item["start_side"] = "RIGHT";
            }

            comments.Add(item);
        }

        var request = new JsonObject
        {
            ["commit_id"] = review.Head,
            ["event"] = review.Verdict switch
            {
                ForgeReviewVerdict.Approve => "APPROVE",
                ForgeReviewVerdict.RequestChanges => "REQUEST_CHANGES",
                _ => "COMMENT"
            },
            ["comments"] = comments
        };
        if (review.Body.Length > 0)
        {
            request["body"] = review.Body;
        }

        var output = runner.Run(ForgeKind.GitHub, directory, ["api", "--hostname", remote.Host, $"repos/{remote.Project}/pulls/{Number(number)}/reviews", "--method", "POST", "--input", "-"], request.ToJsonString());
        Require(remote, output);
    }

    private void PublishOnGitLab(ForgeRemoteModel remote, string directory, int number, ForgeReviewRequestModel review)
    {
        var mergeRequest = $"projects/{Uri.EscapeDataString(remote.Project)}/merge_requests/{Number(number)}";
        var read = runner.Run(ForgeKind.GitLab, directory, ["api", mergeRequest, "--hostname", remote.Host]);
        Require(remote, read);
        var refs = ForgeJson.ReadObject(read.Output, remote.Host, root =>
            root.TryGetProperty("diff_refs", out var diff) && diff.ValueKind == System.Text.Json.JsonValueKind.Object
                ? (Base: ForgeJson.Text(diff, "base_sha"), Start: ForgeJson.Text(diff, "start_sha"), Head: ForgeJson.Text(diff, "head_sha"))
                : throw new ForgeException($"Réponse de {remote.Host} illisible."));
        if (!refs.Head.Equals(review.Head, StringComparison.OrdinalIgnoreCase))
        {
            throw new ForgeException("La MR a changé depuis votre lecture : récupérez sa dernière version (↻), puis publiez.");
        }

        foreach (var comment in review.Comments)
        {
            var position = new JsonObject
            {
                ["position_type"] = "text",
                ["base_sha"] = refs.Base,
                ["start_sha"] = refs.Start,
                ["head_sha"] = refs.Head,
                ["new_path"] = comment.Path,
                ["old_path"] = comment.OldPath ?? comment.Path,
                ["new_line"] = comment.EndLine
            };
            if (comment.OldLine is { } oldLine)
            {
                position["old_line"] = oldLine;
            }

            var note = comment.Line < comment.EndLine ? $"(lignes {comment.Line} à {comment.EndLine})\n\n{comment.Text}" : comment.Text;
            Send(remote, directory, $"{mergeRequest}/draft_notes", new JsonObject { ["note"] = note, ["position"] = position });
        }

        if (review.Body.Length > 0)
        {
            Send(remote, directory, $"{mergeRequest}/draft_notes", new JsonObject { ["note"] = review.Body });
        }

        if (review.Comments.Count > 0 || review.Body.Length > 0)
        {
            Require(remote, runner.Run(ForgeKind.GitLab, directory, ["api", $"{mergeRequest}/draft_notes/bulk_publish", "--method", "POST", "--hostname", remote.Host]));
        }

        if (review.Verdict == ForgeReviewVerdict.Approve)
        {
            Require(remote, runner.Run(ForgeKind.GitLab, directory, ["api", $"{mergeRequest}/approve", "--method", "POST", "--hostname", remote.Host]));
        }
        else if (review.Verdict == ForgeReviewVerdict.RequestChanges)
        {
            runner.Run(ForgeKind.GitLab, directory, ["api", $"{mergeRequest}/unapprove", "--method", "POST", "--hostname", remote.Host]);
        }
    }

    private void Send(ForgeRemoteModel remote, string directory, string path, JsonObject body) =>
        Require(remote, runner.Run(ForgeKind.GitLab, directory, ["api", path, "--method", "POST", "--input", "-", "--hostname", remote.Host], body.ToJsonString()));

    private static void Require(ForgeRemoteModel remote, ForgeOutputModel output)
    {
        if (output.Succeeded)
        {
            return;
        }

        var text = $"{output.Error}\n{output.Output}";
        if (text.Contains("your own pull request", StringComparison.OrdinalIgnoreCase))
        {
            throw new ForgeException("GitHub refuse d’approuver ou de demander des modifications sur votre propre PR : publiez en commentaire.");
        }

        if (text.Contains("must be part of the diff", StringComparison.OrdinalIgnoreCase) || text.Contains("line_code", StringComparison.OrdinalIgnoreCase))
        {
            throw new ForgeException("Une remarque vise une ligne hors du diff de la MR : récupérez sa dernière version (↻) et replacez-la.");
        }

        throw new ForgeException(ForgeErrors.DescribeRequest(remote, output));
    }

    private static bool IsSha(string? value) => value is { Length: 40 } && value.All(Uri.IsHexDigit);

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);
}
