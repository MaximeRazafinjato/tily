using System.Globalization;
using System.Text.Json;

namespace Tily.Core.Forge;

public sealed record ForgeIssueModel(int Number, string Title, string Body, string Url, IReadOnlyList<string> Labels);

public sealed record ForgeIssueListModel(ForgeRemoteModel Forge, bool Mine, IReadOnlyList<ForgeIssueModel> Issues);

public sealed class ForgeIssues(IForgeCommandRunner runner)
{
    public const int Limit = 30;

    private const int MaxSearch = 100;
    private const string GitHubFields = "number,title,body,url,labels";

    public IReadOnlyList<ForgeIssueModel> List(ForgeRemoteModel remote, string directory, bool mine, string? search)
    {
        var text = search?.Trim() is { Length: > 0 } trimmed ? trimmed[..Math.Min(trimmed.Length, MaxSearch)] : null;
        var output = remote.Kind == ForgeKind.GitHub
            ? runner.Run(ForgeKind.GitHub, directory, GitHubArguments(remote, mine, text))
            : runner.Run(ForgeKind.GitLab, directory, ["api", GitLabPath(remote, mine, text), "--hostname", remote.Host]);
        return output.Succeeded ? Parse(output.Output, remote) : throw new ForgeException(ForgeErrors.Describe(remote, output));
    }

    public void Close(ForgeRemoteModel remote, string directory, int number)
    {
        if (number <= 0)
        {
            throw new ForgeException("Numéro d’issue invalide.");
        }

        var issue = number.ToString(CultureInfo.InvariantCulture);
        var output = remote.Kind == ForgeKind.GitHub
            ? runner.Run(ForgeKind.GitHub, directory, ["issue", "close", issue, "--repo", $"{remote.Host}/{remote.Project}"])
            : runner.Run(ForgeKind.GitLab, directory, ["api", $"projects/{Uri.EscapeDataString(remote.Project)}/issues/{issue}", "--hostname", remote.Host, "--method", "PUT", "-f", "state_event=close"]);
        if (!output.Succeeded)
        {
            throw new ForgeException(ForgeErrors.Describe(remote, output));
        }
    }

    private static List<string> GitHubArguments(ForgeRemoteModel remote, bool mine, string? text)
    {
        List<string> arguments = ["issue", "list", "--repo", $"{remote.Host}/{remote.Project}", "--state", "open", "--limit", Limit.ToString(CultureInfo.InvariantCulture), "--json", GitHubFields];
        if (mine)
        {
            arguments.AddRange(["--assignee", "@me"]);
        }

        if (text is not null)
        {
            arguments.AddRange(["--search", text]);
        }

        return arguments;
    }

    private static string GitLabPath(ForgeRemoteModel remote, bool mine, string? text)
    {
        var path = $"projects/{Uri.EscapeDataString(remote.Project)}/issues?state=opened&per_page={Limit.ToString(CultureInfo.InvariantCulture)}&order_by=updated_at&sort=desc&scope={(mine ? "assigned_to_me" : "all")}";
        return text is null ? path : $"{path}&search={Uri.EscapeDataString(text)}";
    }

    private static IReadOnlyList<ForgeIssueModel> Parse(string json, ForgeRemoteModel remote)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().Select(item => Issue(item, remote.Kind)).Where(issue => issue.Number > 0).ToList()
                : throw new ForgeException($"Réponse de {remote.Host} illisible.");
        }
        catch (JsonException)
        {
            throw new ForgeException($"Réponse de {remote.Host} illisible.");
        }
    }

    private static ForgeIssueModel Issue(JsonElement item, ForgeKind kind) =>
        kind == ForgeKind.GitHub
            ? new ForgeIssueModel(ForgeJson.Number(item, "number"), ForgeJson.Text(item, "title"), ForgeJson.Text(item, "body"), ForgeJson.Text(item, "url"), ForgeJson.Items(item, "labels").Select(label => ForgeJson.Text(label, "name")).ToList())
            : new ForgeIssueModel(ForgeJson.Number(item, "iid"), ForgeJson.Text(item, "title"), ForgeJson.Text(item, "description"), ForgeJson.Text(item, "web_url"), ForgeJson.Items(item, "labels").Select(label => label.ValueKind == JsonValueKind.String ? label.GetString() ?? string.Empty : string.Empty).ToList());
}
