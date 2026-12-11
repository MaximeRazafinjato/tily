using System.Text.RegularExpressions;

namespace Tily.Core.Git;

public static partial class GitAutoFetchGuard
{
    public const string UnreadableConfiguration = "configuration illisible";

    public static string? RunnableSetting(GitRepository repository)
    {
        if (repository.RepositorySettingNames() is not { } names)
        {
            return UnreadableConfiguration;
        }

        return names.FirstOrDefault(name => RunnableName().IsMatch(name)) ?? HelperRemote(repository);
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
