using System.Globalization;
using System.Text.Json;

namespace Tily.Core.Forge;

public sealed record ForgeAutoMergeModel(bool Allowed, bool Enabled, string? Reason);

public sealed class ForgeAutoMerge(IForgeCommandRunner runner)
{
    private const string GitHubRepositoryFields = "autoMergeAllowed,mergeCommitAllowed,squashMergeAllowed,rebaseMergeAllowed";
    private const string GitHubNotAllowed = "Le dépôt n’autorise pas la fusion automatique (réglage « Allow auto-merge » de GitHub).";

    public ForgeAutoMergeModel Read(ForgeRemoteModel remote, string directory, int number)
    {
        RequireNumber(number);
        if (remote.Kind == ForgeKind.GitLab)
        {
            var mergeRequest = Run(remote, directory, ["api", GitLabMergeRequest(remote, number), "--hostname", remote.Host]);
            return ForgeJson.ReadObject(mergeRequest, remote.Host, root => new ForgeAutoMergeModel(true, ForgeJson.Flag(root, "merge_when_pipeline_succeeds"), null));
        }

        var method = GitHubMethod(remote, directory);
        if (method is null)
        {
            return new ForgeAutoMergeModel(false, false, GitHubNotAllowed);
        }

        var pullRequest = Run(remote, directory, ["pr", "view", Number(number), "--repo", GitHubRepository(remote), "--json", "autoMergeRequest"]);
        return ForgeJson.ReadObject(pullRequest, remote.Host, root => new ForgeAutoMergeModel(
            true,
            root.ValueKind == JsonValueKind.Object && root.TryGetProperty("autoMergeRequest", out var request) && request.ValueKind == JsonValueKind.Object,
            null));
    }

    public void Enable(ForgeRemoteModel remote, string directory, int number)
    {
        RequireNumber(number);
        if (remote.Kind == ForgeKind.GitLab)
        {
            RunEnable(remote, directory, ["api", $"{GitLabMergeRequest(remote, number)}/merge", "--hostname", remote.Host, "--method", "PUT", "-F", "merge_when_pipeline_succeeds=true"]);
            return;
        }

        var method = GitHubMethod(remote, directory) ?? throw new ForgeException(GitHubNotAllowed);
        RunEnable(remote, directory, ["pr", "merge", Number(number), "--repo", GitHubRepository(remote), "--auto", method]);
    }

    private void RunEnable(ForgeRemoteModel remote, string directory, IReadOnlyList<string> arguments)
    {
        var output = runner.Run(remote.Kind, directory, arguments);
        if (output.Succeeded)
        {
            return;
        }

        var text = $"{output.Error}\n{output.Output}";
        if (text.Contains("clean status", StringComparison.OrdinalIgnoreCase) || text.Contains("protected branch rules not configured", StringComparison.OrdinalIgnoreCase))
        {
            throw new ForgeException("GitHub n’attend aucune vérification sur la branche cible : il n’y a rien à attendre, fusionnez la PR depuis GitHub.");
        }

        if (text.Contains("405", StringComparison.Ordinal) || text.Contains("method not allowed", StringComparison.OrdinalIgnoreCase))
        {
            throw new ForgeException("GitLab refuse la fusion automatique : la MR n’est pas fusionnable (conflits, brouillon, approbations ou pipeline en échec).");
        }

        throw new ForgeException(ForgeErrors.Describe(remote, output));
    }

    public void Disable(ForgeRemoteModel remote, string directory, int number)
    {
        RequireNumber(number);
        if (remote.Kind == ForgeKind.GitLab)
        {
            Run(remote, directory, ["api", $"{GitLabMergeRequest(remote, number)}/cancel_merge_when_pipeline_succeeds", "--hostname", remote.Host, "--method", "POST"]);
            return;
        }

        Run(remote, directory, ["pr", "merge", Number(number), "--repo", GitHubRepository(remote), "--disable-auto"]);
    }

    private string? GitHubMethod(ForgeRemoteModel remote, string directory)
    {
        var repository = Run(remote, directory, ["repo", "view", GitHubRepository(remote), "--json", GitHubRepositoryFields]);
        return ForgeJson.ReadObject(repository, remote.Host, root =>
        {
            if (!ForgeJson.Flag(root, "autoMergeAllowed"))
            {
                return null;
            }

            return ForgeJson.Flag(root, "mergeCommitAllowed") ? "--merge"
                : ForgeJson.Flag(root, "squashMergeAllowed") ? "--squash"
                : ForgeJson.Flag(root, "rebaseMergeAllowed") ? "--rebase"
                : null;
        });
    }

    private string Run(ForgeRemoteModel remote, string directory, IReadOnlyList<string> arguments)
    {
        var output = runner.Run(remote.Kind, directory, arguments);
        return output.Succeeded ? output.Output : throw new ForgeException(ForgeErrors.Describe(remote, output));
    }

    private static void RequireNumber(int number)
    {
        if (number <= 0)
        {
            throw new ForgeException("Numéro de MR invalide.");
        }
    }

    private static string Number(int number) => number.ToString(CultureInfo.InvariantCulture);

    private static string GitHubRepository(ForgeRemoteModel remote) => $"{remote.Host}/{remote.Project}";

    private static string GitLabMergeRequest(ForgeRemoteModel remote, int number) =>
        $"projects/{Uri.EscapeDataString(remote.Project)}/merge_requests/{Number(number)}";
}
