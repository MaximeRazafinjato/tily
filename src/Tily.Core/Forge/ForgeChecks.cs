using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Tily.Core.Forge;

[JsonConverter(typeof(JsonStringEnumConverter<ForgeCheckState>))]
public enum ForgeCheckState
{
    [JsonStringEnumMemberName("pending")] Pending,
    [JsonStringEnumMemberName("success")] Success,
    [JsonStringEnumMemberName("failure")] Failure,
    [JsonStringEnumMemberName("skipped")] Skipped
}

public sealed record ForgeCheckModel(string Name, ForgeCheckState State, string Url, string? Job);

public sealed record ForgeChecksModel(ForgeCheckState? Overall, IReadOnlyList<ForgeCheckModel> Checks);

public sealed record ForgeCheckLogModel(string Name, string Url, string Log);

public sealed partial class ForgeChecks(IForgeCommandRunner runner)
{
    private const int MaxLogLines = 200;
    private const int MaxLogChars = 30_000;
    private const string GitHubFields = "name,state,bucket,link";
    private const string NoChecks = "no checks reported";
    private const string NoLog = "Pas de journal lisible pour ce contrôle : ouvrez-le pour le détail.";

    public ForgeChecksModel List(ForgeRemoteModel remote, string directory, int number)
    {
        if (number <= 0)
        {
            throw new ForgeException("Numéro de MR invalide.");
        }

        var checks = remote.Kind == ForgeKind.GitHub ? GitHubChecks(remote, directory, number) : GitLabChecks(remote, directory, number);
        return new ForgeChecksModel(Overall(checks), checks);
    }

    public ForgeCheckLogModel Log(ForgeRemoteModel remote, string directory, string? job, string name, string url)
    {
        if (job is null || !JobId().IsMatch(job))
        {
            return new ForgeCheckLogModel(name, url, NoLog);
        }

        var output = remote.Kind == ForgeKind.GitHub
            ? runner.Run(ForgeKind.GitHub, directory, ["run", "view", "--job", job, "--log-failed", "--repo", $"{remote.Host}/{remote.Project}"])
            : runner.Run(ForgeKind.GitLab, directory, ["api", $"{Project(remote)}/jobs/{job}/trace", "--hostname", remote.Host]);
        if (!output.Succeeded)
        {
            throw new ForgeException(ForgeErrors.Describe(remote, output));
        }

        var log = Tail(output.Output);
        return new ForgeCheckLogModel(name, url, log.Length == 0 ? NoLog : log);
    }

    public static ForgeCheckState? Overall(IReadOnlyList<ForgeCheckModel> checks) =>
        checks.Any(check => check.State == ForgeCheckState.Failure) ? ForgeCheckState.Failure
        : checks.Any(check => check.State == ForgeCheckState.Pending) ? ForgeCheckState.Pending
        : checks.Any(check => check.State == ForgeCheckState.Success) ? ForgeCheckState.Success
        : checks.Count > 0 ? ForgeCheckState.Skipped
        : null;

    public static string Tail(string log)
    {
        var clean = SectionMarker().Replace(AnsiEscape().Replace(log, string.Empty), string.Empty).Replace("\r\n", "\n").Replace('\r', '\n').TrimEnd();
        var lines = clean.Split('\n');
        var kept = string.Join("\n", lines.Length > MaxLogLines ? lines[^MaxLogLines..] : lines);
        return kept.Length > MaxLogChars ? kept[^MaxLogChars..] : kept;
    }

    private List<ForgeCheckModel> GitHubChecks(ForgeRemoteModel remote, string directory, int number)
    {
        var output = runner.Run(ForgeKind.GitHub, directory, ["pr", "checks", number.ToString(CultureInfo.InvariantCulture), "--repo", $"{remote.Host}/{remote.Project}", "--json", GitHubFields]);
        if (output.Output.TrimStart().StartsWith('['))
        {
            return Read(output.Output, remote, item => new ForgeCheckModel(ForgeJson.Text(item, "name"), GitHubState(ForgeJson.Text(item, "bucket")), ForgeJson.Text(item, "link"), GitHubJob(ForgeJson.Text(item, "link"))));
        }

        return output.Error.Contains(NoChecks, StringComparison.OrdinalIgnoreCase) || output.Output.Contains(NoChecks, StringComparison.OrdinalIgnoreCase)
            ? []
            : throw new ForgeException(ForgeErrors.Describe(remote, output));
    }

    private List<ForgeCheckModel> GitLabChecks(ForgeRemoteModel remote, string directory, int number)
    {
        var pipelines = Api(remote, directory, $"{Project(remote)}/merge_requests/{number.ToString(CultureInfo.InvariantCulture)}/pipelines?per_page=1");
        var pipeline = Read(pipelines, remote, item => LongId(item, "id")).FirstOrDefault();
        if (pipeline <= 0)
        {
            return [];
        }

        var jobs = Api(remote, directory, $"{Project(remote)}/pipelines/{pipeline.ToString(CultureInfo.InvariantCulture)}/jobs?per_page=100");
        return Read(jobs, remote, item => new ForgeCheckModel(
            ForgeJson.Text(item, "name"),
            GitLabState(ForgeJson.Text(item, "status"), ForgeJson.Flag(item, "allow_failure")),
            ForgeJson.Text(item, "web_url"),
            LongId(item, "id").ToString(CultureInfo.InvariantCulture)));
    }

    private string Api(ForgeRemoteModel remote, string directory, string path)
    {
        var output = runner.Run(ForgeKind.GitLab, directory, ["api", path, "--hostname", remote.Host]);
        return output.Succeeded ? output.Output : throw new ForgeException(ForgeErrors.Describe(remote, output));
    }

    private static List<T> Read<T>(string json, ForgeRemoteModel remote, Func<JsonElement, T> read)
    {
        try
        {
            using var document = JsonDocument.Parse(json);
            return document.RootElement.ValueKind == JsonValueKind.Array
                ? document.RootElement.EnumerateArray().Select(read).ToList()
                : throw new ForgeException($"Réponse de {remote.Host} illisible.");
        }
        catch (JsonException)
        {
            throw new ForgeException($"Réponse de {remote.Host} illisible.");
        }
    }

    private static long LongId(JsonElement item, string name) =>
        item.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt64(out var id) ? id : 0;

    private static string Project(ForgeRemoteModel remote) => $"projects/{Uri.EscapeDataString(remote.Project)}";

    private static ForgeCheckState GitHubState(string bucket) => bucket switch
    {
        "pass" => ForgeCheckState.Success,
        "fail" => ForgeCheckState.Failure,
        "pending" => ForgeCheckState.Pending,
        _ => ForgeCheckState.Skipped
    };

    private static ForgeCheckState GitLabState(string status, bool allowFailure) => status switch
    {
        "success" => ForgeCheckState.Success,
        "failed" => allowFailure ? ForgeCheckState.Skipped : ForgeCheckState.Failure,
        "created" or "pending" or "running" or "preparing" or "waiting_for_resource" or "scheduled" => ForgeCheckState.Pending,
        _ => ForgeCheckState.Skipped
    };

    private static string? GitHubJob(string link) => GitHubJobLink().Match(link) is { Success: true } match ? match.Groups[1].Value : null;

    [GeneratedRegex(@"^\d{1,20}$")]
    private static partial Regex JobId();

    [GeneratedRegex(@"/actions/runs/\d+/job/(\d+)")]
    private static partial Regex GitHubJobLink();

    [GeneratedRegex(@"\x1B\[[0-9;?]*[A-Za-z]")]
    private static partial Regex AnsiEscape();

    [GeneratedRegex(@"section_(start|end):\d+:[^\r\n]*?(\r|$)", RegexOptions.Multiline)]
    private static partial Regex SectionMarker();
}
