using System.Text.RegularExpressions;

namespace Tily.Core.Git;

public static partial class GitAutoFetchGuard
{
    public const string UnreadableConfiguration = "configuration illisible";
    private const char ScopeSeparator = '\t';
    private static readonly HashSet<string> RepositoryScopes = new(StringComparer.Ordinal) { "local", "worktree" };

    public static string? RunnableSetting(GitRepository repository)
    {
        var settings = repository.Run(GitRunOptionsModel.Reading, "config", "--list", "--show-scope", "--name-only", "--includes");
        if (!settings.Succeeded)
        {
            return UnreadableConfiguration;
        }

        var runnable = settings.Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(ScopeSeparator, 2))
            .Where(parts => parts.Length == 2 && RepositoryScopes.Contains(parts[0]))
            .Select(parts => parts[1])
            .FirstOrDefault(name => RunnableName().IsMatch(name));
        return runnable ?? HelperRemote(repository);
    }

    private static string? HelperRemote(GitRepository repository)
    {
        var urls = repository.Run(GitRunOptionsModel.Reading, "config", "--get-regexp", @"^remote\..*\.url$");
        return urls.Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(line => line.Split(' ', 2))
            .FirstOrDefault(parts => parts.Length == 2 && TransportHelper().IsMatch(parts[1]))?[0];
    }

    [GeneratedRegex(@"^(credential\.(.+\.)?helper|core\.(sshcommand|gitproxy|askpass)|remote\..+\.(uploadpack|receivepack|vcs)|protocol\.(.+\.)?allow|url\..+\.(insteadof|pushinsteadof))$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex RunnableName();

    [GeneratedRegex(@"^[A-Za-z][A-Za-z0-9+.-]*::", RegexOptions.CultureInvariant)]
    private static partial Regex TransportHelper();
}
