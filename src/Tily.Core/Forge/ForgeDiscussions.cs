using System.Globalization;
using System.Text.Json;

namespace Tily.Core.Forge;

public sealed record ForgeNoteModel(string Author, string Body);

public sealed record ForgeDiscussionModel(string Id, string? Path, int? Line, bool Resolved, string Url, IReadOnlyList<ForgeNoteModel> Notes);

public sealed class ForgeDiscussions(IForgeCommandRunner runner)
{
    private const int MaxNoteChars = 4000;
    public const int MaxReplyChars = 10000;
    private const int MaxDiscussionIdChars = 200;
    private const string GitHubReply = "mutation($thread: ID!, $body: String!) { addPullRequestReviewThreadReply(input: { pullRequestReviewThreadId: $thread, body: $body }) { comment { id } } }";
    private const string GitHubResolve = "mutation($thread: ID!) { resolveReviewThread(input: { threadId: $thread }) { thread { isResolved } } }";
    private const string GitHubQuery =
        "query($owner: String!, $repo: String!, $number: Int!) { repository(owner: $owner, name: $repo) { pullRequest(number: $number) { reviewThreads(first: 100) { nodes { id isResolved path line comments(first: 30) { nodes { author { login } body url } } } } } } }";

    public IReadOnlyList<ForgeDiscussionModel> List(ForgeRemoteModel remote, string directory, int number)
    {
        if (number <= 0)
        {
            throw new ForgeException("Numéro de MR invalide.");
        }

        return remote.Kind == ForgeKind.GitHub ? GitHub(remote, directory, number) : GitLab(remote, directory, number);
    }

    private List<ForgeDiscussionModel> GitHub(ForgeRemoteModel remote, string directory, int number)
    {
        var parts = remote.Project.Split('/');
        var output = runner.Run(ForgeKind.GitHub, directory, ["api", "graphql", "--hostname", remote.Host, "-f", $"query={GitHubQuery}", "-F", $"owner={parts[0]}", "-F", $"repo={parts[^1]}", "-F", $"number={number.ToString(CultureInfo.InvariantCulture)}"]);
        if (!output.Succeeded)
        {
            throw new ForgeException(ForgeErrors.Describe(remote, output));
        }

        return Parse(output.Output, remote, root =>
            Path(root, "data", "repository", "pullRequest", "reviewThreads", "nodes") is { ValueKind: JsonValueKind.Array } threads
                ? threads.EnumerateArray().Select(thread =>
                {
                    var notes = Path(thread, "comments", "nodes") is { ValueKind: JsonValueKind.Array } comments
                        ? comments.EnumerateArray().Select(comment => Note(Path(comment, "author") is { } author ? ForgeJson.Text(author, "login") : string.Empty, ForgeJson.Text(comment, "body"))).ToList()
                        : [];
                    var url = Path(thread, "comments", "nodes") is { ValueKind: JsonValueKind.Array } first && first.GetArrayLength() > 0 ? ForgeJson.Text(first[0], "url") : string.Empty;
                    return new ForgeDiscussionModel(ForgeJson.Text(thread, "id"), NullIfEmpty(ForgeJson.Text(thread, "path")), LineOf(thread, "line"), ForgeJson.Flag(thread, "isResolved"), url, notes);
                }).ToList()
                : throw new ForgeException($"Réponse de {remote.Host} illisible."));
    }

    private List<ForgeDiscussionModel> GitLab(ForgeRemoteModel remote, string directory, int number)
    {
        var path = $"projects/{Uri.EscapeDataString(remote.Project)}/merge_requests/{number.ToString(CultureInfo.InvariantCulture)}/discussions?per_page=100";
        var output = runner.Run(ForgeKind.GitLab, directory, ["api", path, "--hostname", remote.Host]);
        if (!output.Succeeded)
        {
            throw new ForgeException(ForgeErrors.Describe(remote, output));
        }

        return Parse(output.Output, remote, root =>
            root.ValueKind == JsonValueKind.Array
                ? root.EnumerateArray()
                    .Select(discussion => (discussion, notes: ForgeJson.Items(discussion, "notes").Where(note => !ForgeJson.Flag(note, "system") && ForgeJson.Flag(note, "resolvable")).ToList()))
                    .Where(entry => entry.notes.Count > 0)
                    .Select(entry =>
                    {
                        var first = entry.notes[0];
                        var position = Path(first, "position");
                        return new ForgeDiscussionModel(
                            ForgeJson.Text(entry.discussion, "id"),
                            position is { } at ? NullIfEmpty(ForgeJson.Text(at, "new_path")) : null,
                            position is { } line ? LineOf(line, "new_line") : null,
                            entry.notes.All(note => ForgeJson.Flag(note, "resolved")),
                            string.Empty,
                            entry.notes.Select(note => Note(Path(note, "author") is { } author ? ForgeJson.Text(author, "username") : string.Empty, ForgeJson.Text(note, "body"))).ToList());
                    })
                    .ToList()
                : throw new ForgeException($"Réponse de {remote.Host} illisible."));
    }

    public void Reply(ForgeRemoteModel remote, string directory, int number, string discussion, string body)
    {
        RequireTarget(number, discussion);
        var text = body?.Trim() ?? string.Empty;
        if (text.Length is 0 or > MaxReplyChars)
        {
            throw new ForgeException($"Écrivez une réponse ({MaxReplyChars} caractères au plus).");
        }

        var output = remote.Kind == ForgeKind.GitHub
            ? runner.Run(ForgeKind.GitHub, directory, ["api", "graphql", "--hostname", remote.Host, "-f", $"query={GitHubReply}", "-f", $"thread={discussion}", "-f", $"body={text}"])
            : runner.Run(ForgeKind.GitLab, directory, ["api", $"{GitLabDiscussion(remote, number, discussion)}/notes", "--hostname", remote.Host, "--method", "POST", "-f", $"body={text}"]);
        if (!output.Succeeded)
        {
            throw new ForgeException(ForgeErrors.Describe(remote, output));
        }
    }

    public void Resolve(ForgeRemoteModel remote, string directory, int number, string discussion)
    {
        RequireTarget(number, discussion);
        var output = remote.Kind == ForgeKind.GitHub
            ? runner.Run(ForgeKind.GitHub, directory, ["api", "graphql", "--hostname", remote.Host, "-f", $"query={GitHubResolve}", "-f", $"thread={discussion}"])
            : runner.Run(ForgeKind.GitLab, directory, ["api", GitLabDiscussion(remote, number, discussion), "--hostname", remote.Host, "--method", "PUT", "-F", "resolved=true"]);
        if (!output.Succeeded)
        {
            throw new ForgeException(ForgeErrors.Describe(remote, output));
        }
    }

    private static void RequireTarget(int number, string discussion)
    {
        if (number <= 0)
        {
            throw new ForgeException("Numéro de MR invalide.");
        }

        if (string.IsNullOrWhiteSpace(discussion) || discussion.Length > MaxDiscussionIdChars || discussion.Any(char.IsWhiteSpace) || discussion.StartsWith('-'))
        {
            throw new ForgeException("Discussion invalide.");
        }
    }

    private static string GitLabDiscussion(ForgeRemoteModel remote, int number, string discussion) =>
        $"projects/{Uri.EscapeDataString(remote.Project)}/merge_requests/{number.ToString(CultureInfo.InvariantCulture)}/discussions/{Uri.EscapeDataString(discussion)}";

    private static List<ForgeDiscussionModel> Parse(string json, ForgeRemoteModel remote, Func<JsonElement, List<ForgeDiscussionModel>> read)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return read(document.RootElement);
        }
        catch (JsonException)
        {
            throw new ForgeException($"Réponse de {remote.Host} illisible.");
        }
    }

    private static ForgeNoteModel Note(string author, string body) => new(author, body.Length > MaxNoteChars ? body[..MaxNoteChars] + "…" : body);

    private static JsonElement? Path(JsonElement element, params string[] names)
    {
        var current = element;
        foreach (var name in names)
        {
            if (current.ValueKind != JsonValueKind.Object || !current.TryGetProperty(name, out current))
            {
                return null;
            }
        }

        return current.ValueKind == JsonValueKind.Null ? null : current;
    }

    private static int? LineOf(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var line) ? line : null;

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
