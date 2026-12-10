namespace Tily.Core.Git;

public sealed class GitRepository
{
    private readonly GitRunner _runner;

    public GitRepository(GitRunner runner, GitLocationModel location)
    {
        _runner = runner;
        Location = location;
    }

    private const string NotRepository = "not a git repository";
    private const char ScopeSeparator = '\t';
    private static readonly HashSet<string> RepositoryScopes = new(StringComparer.Ordinal) { "local", "worktree" };

    public GitLocationModel Location { get; }

    public string Root => Location.Root;

    public static GitLocationModel? Locate(GitRunner runner, string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return null;
        }

        var output = runner.Run(folder, ["rev-parse", "--path-format=absolute", "--show-toplevel", "--git-dir", "--git-common-dir"], GitRunOptionsModel.Reading);
        var lines = output.Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (!output.Succeeded || lines.Length < 3)
        {
            return null;
        }

        return new GitLocationModel(NormalizePath(lines[0]), NormalizePath(lines[1]), NormalizePath(lines[2]));
    }

    public static string? AccessProblem(GitRunner runner, string folder)
    {
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            return null;
        }

        var output = runner.Run(folder, ["rev-parse", "--git-dir"], new GitRunOptionsModel(NeutralLocale: true, WithoutHooks: true));
        return output.Succeeded || output.Error.Contains(NotRepository, StringComparison.OrdinalIgnoreCase) ? null : output.Details;
    }

    public static GitRepository Open(GitRunner runner, string folder) =>
        new(runner, Locate(runner, folder) ?? throw new GitCommandException($"Aucun dépôt Git dans {folder}.", string.Empty));

    public GitOutputModel Run(params string[] arguments) => _runner.Run(Root, arguments);

    public GitOutputModel Run(GitRunOptionsModel options, params string[] arguments) => _runner.Run(Root, arguments, options);

    public string Read(params string[] arguments) => Require(Run(arguments), $"La commande « git {arguments.FirstOrDefault()} » a échoué.");

    public string Read(GitRunOptionsModel options, params string[] arguments) => Require(Run(options, arguments), $"La commande « git {arguments.FirstOrDefault()} » a échoué.");

    public byte[] ReadBytes(params string[] arguments) => _runner.ReadBytes(Root, arguments);

    public byte[] ReadBytes(GitRunOptionsModel options, params string[] arguments) => _runner.ReadBytes(Root, options, arguments);

    public static string Require(GitOutputModel output, string failure) =>
        output.Succeeded ? output.Output : throw new GitCommandException(failure, output.Details);

    public string? HeadSha() => ValueOf(Run(GitRunOptionsModel.Reading, "rev-parse", "--verify", "-q", "HEAD^{commit}"));

    public string? CurrentBranch() => ValueOf(Run(GitRunOptionsModel.Reading, "symbolic-ref", "-q", "--short", "HEAD"));

    public (string? Sha, string? Branch) HeadAndBranch()
    {
        var branchRead = Task.Run(CurrentBranch);
        var sha = HeadSha();
        return (sha, branchRead.GetAwaiter().GetResult());
    }

    public string? Resolve(string revision) => ValueOf(Run(GitRunOptionsModel.Reading, "rev-parse", "--verify", "-q", $"{GitNames.RequireRevision(revision)}^{{commit}}"));

    public string? RefValue(string refName) => ValueOf(Run(GitRunOptionsModel.Reading, "rev-parse", "--verify", "-q", refName));

    public string RequireCommit(string? revision) =>
        Resolve(GitNames.RequireRevision(revision)) ?? throw new GitCommandException($"Référence introuvable : « {revision} ».", string.Empty);

    public (string Sha, IReadOnlyList<string> Parents) RequireCommitAndParents(string? revision)
    {
        var line = ValueOf(Run(GitRunOptionsModel.Reading, "rev-list", "--parents", "-n", "1", $"{GitNames.RequireRevision(revision)}^{{commit}}", "--"));
        var shas = line?.Split(' ', StringSplitOptions.RemoveEmptyEntries) ?? throw new GitCommandException($"Référence introuvable : « {revision} ».", string.Empty);
        return (shas[0], shas[1..]);
    }

    public void RequireNoOperation()
    {
        if (Operation() is { } operation)
        {
            throw new GitCommandException($"{GitOperationNames.Label(operation)} en cours : terminez ou annulez l’opération d’abord.", string.Empty);
        }
    }

    public string? Config(string key) => ValueOf(Run(GitRunOptionsModel.Reading, "config", "--get", key));

    public GitConfigModel ConfigSnapshot() => GitConfigModel.Parse(Read(GitRunOptionsModel.Reading, "config", "-z", "--list"));

    public IReadOnlyList<string>? RepositorySettingNames()
    {
        var settings = Run(GitRunOptionsModel.Reading, "config", "--list", "--show-scope", "--name-only", "--includes");
        return settings.Succeeded
            ? settings.Output
                .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(line => line.Split(ScopeSeparator, 2))
                .Where(parts => parts.Length == 2 && RepositoryScopes.Contains(parts[0]))
                .Select(parts => parts[1])
                .ToList()
            : null;
    }

    public bool HasStagedChanges()
    {
        var output = Run(GitRunOptionsModel.Reading, "diff", "--cached", "--quiet");
        return output.ExitCode switch
        {
            0 => false,
            1 => true,
            _ => throw new GitCommandException("La lecture des modifications staged a échoué.", output.Details)
        };
    }

    public bool IsAncestor(string ancestor, string descendant) => Run(GitRunOptionsModel.Reading, "merge-base", "--is-ancestor", ancestor, descendant).Succeeded;

    public bool IsPublished(string sha) => Read(GitRunOptionsModel.Reading, "for-each-ref", "--contains", sha, "--count=1", "--format=%(refname)", "refs/remotes").Trim().Length > 0;

    public IReadOnlyList<string> Remotes() => Read(GitRunOptionsModel.Reading, "remote").Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

    public GitOperationKind? Operation()
    {
        var directory = Location.GitDirectory;
        if (Directory.Exists(Path.Combine(directory, "rebase-merge")) || (Directory.Exists(Path.Combine(directory, "rebase-apply")) && !File.Exists(Path.Combine(directory, "rebase-apply", "applying"))))
        {
            return GitOperationKind.Rebase;
        }

        if (File.Exists(Path.Combine(directory, "MERGE_HEAD")))
        {
            return GitOperationKind.Merge;
        }

        if (File.Exists(Path.Combine(directory, "CHERRY_PICK_HEAD")))
        {
            return GitOperationKind.CherryPick;
        }

        return File.Exists(Path.Combine(directory, "REVERT_HEAD")) ? GitOperationKind.Revert : null;
    }

    public GitStatusModel Status(int limit = GitStatusParser.MaxFilesPerGroup) =>
        GitStatusParser.Parse(Read(GitFilterGuard.Reading(this), "status", "--porcelain=v2", "--branch", "-z", "--untracked-files=all"), limit);

    public string FullPath(string relativePath) => Path.GetFullPath(Path.Combine(Root, GitNames.RequireRelativePath(relativePath)));

    public static string Short(string? sha) => sha is { Length: > 7 } ? sha[..7] : sha ?? string.Empty;

    public static string? ValueOf(GitOutputModel output)
    {
        var value = output.Output.Trim();
        return output.Succeeded && value.Length > 0 ? value : null;
    }

    private static string NormalizePath(string path) => Path.GetFullPath(path.Replace('/', Path.DirectorySeparatorChar));
}
