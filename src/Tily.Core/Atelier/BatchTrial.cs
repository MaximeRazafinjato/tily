using System.Text.Json.Serialization;
using Tily.Core.Git;

namespace Tily.Core.Atelier;

[JsonConverter(typeof(JsonStringEnumConverter<BatchTrialOutcome>))]
public enum BatchTrialOutcome
{
    [JsonStringEnumMemberName("merged")] Merged,
    [JsonStringEnumMemberName("included")] Included,
    [JsonStringEnumMemberName("conflict")] Conflict,
    [JsonStringEnumMemberName("missing")] Missing,
    [JsonStringEnumMemberName("failed")] Failed,
}

public sealed record BatchTrialBranchModel(string Branch, BatchTrialOutcome Outcome, IReadOnlyList<string> Files, string? Message);

public sealed record BatchTrialModel(string Base, string Head, IReadOnlyList<BatchTrialBranchModel> Branches);

public sealed class BatchTrialException(string message) : Exception(message);

public sealed class BatchTrial
{
    public const int MaxBranches = 12;
    public const int MaxFiles = 20;
    public const int MaxMessageChars = 300;

    private readonly GitRunner _runner;

    public BatchTrial(GitRunner runner) => _runner = runner;

    public BatchTrialModel Run(string worktree, string trialBranch, string baseRef, IReadOnlyList<string> branches)
    {
        if (branches.Count is 0 or > MaxBranches)
        {
            throw new BatchTrialException($"Un essai réunit de 1 à {MaxBranches} branches.");
        }

        var repository = RequireTrialWorktree(worktree, trialBranch);
        if (repository.Run("status", "--porcelain", "--untracked-files=no").Output.Trim().Length > 0)
        {
            throw new BatchTrialException("Le worktree d’essai a des modifications suivies non validées : annulez-les avant un nouvel essai.");
        }

        var baseCommit = CommitOf(repository, baseRef) ?? throw new BatchTrialException($"La base « {baseRef} » est introuvable.");
        GitRepository.Require(repository.Run("reset", "--quiet", "--hard", baseCommit), "Impossible de remettre le worktree d’essai sur sa base.");
        var results = branches.Select(branch => Merge(repository, branch)).ToList();
        return new BatchTrialModel(baseRef, repository.Read("rev-parse", "HEAD").Trim(), results);
    }

    private GitRepository RequireTrialWorktree(string worktree, string trialBranch)
    {
        var location = GitRepository.Locate(_runner, worktree) ?? throw new BatchTrialException($"Le worktree d’essai est introuvable : {worktree}.");
        var repository = new GitRepository(_runner, location);
        var gitDirectory = repository.Run("rev-parse", "--path-format=absolute", "--git-dir").Output.Trim();
        var commonDirectory = repository.Run("rev-parse", "--path-format=absolute", "--git-common-dir").Output.Trim();
        var current = repository.Run("symbolic-ref", "--quiet", "--short", "HEAD").Output.Trim();
        if (!SameFolder(location.Root, worktree) || SameFolder(gitDirectory, commonDirectory) || current != trialBranch)
        {
            throw new BatchTrialException("Ce dossier n’est pas le worktree d’essai du lot : Tily ne le remet pas à zéro.");
        }

        return repository;
    }

    private static BatchTrialBranchModel Merge(GitRepository repository, string branch)
    {
        var commit = branch.StartsWith('-') ? null : CommitOf(repository, $"refs/heads/{branch}");
        if (commit is null)
        {
            return new BatchTrialBranchModel(branch, BatchTrialOutcome.Missing, [], "Branche introuvable.");
        }

        if (repository.IsAncestor(commit, "HEAD"))
        {
            return new BatchTrialBranchModel(branch, BatchTrialOutcome.Included, [], null);
        }

        var merge = repository.Run("merge", "--no-ff", "--no-edit", "-m", $"Essai du lot : {branch}", $"refs/heads/{branch}");
        if (merge.Succeeded)
        {
            return new BatchTrialBranchModel(branch, BatchTrialOutcome.Merged, [], null);
        }

        var files = repository.Run("diff", "--name-only", "--diff-filter=U").Output
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Take(MaxFiles)
            .ToList();
        repository.Run("merge", "--abort");
        repository.Run("reset", "--quiet", "--hard", "HEAD");
        return files.Count > 0
            ? new BatchTrialBranchModel(branch, BatchTrialOutcome.Conflict, files, null)
            : new BatchTrialBranchModel(branch, BatchTrialOutcome.Failed, [], Clip(merge.Details));
    }

    private static string? CommitOf(GitRepository repository, string reference) =>
        reference.StartsWith('-') ? null : GitRepository.ValueOf(repository.Run("rev-parse", "--verify", "--quiet", $"{reference}^{{commit}}"));

    private static bool SameFolder(string first, string second) =>
        string.Equals(Path.GetFullPath(first).TrimEnd('\\', '/'), Path.GetFullPath(second).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    private static string Clip(string text) => text.Length > MaxMessageChars ? text[..MaxMessageChars] + "…" : text;
}
