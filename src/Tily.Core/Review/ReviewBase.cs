using Tily.Core.Git;

namespace Tily.Core.Review;

public static class ReviewBase
{
    private const string Origin = "origin/";
    private static readonly string[] Fallbacks = ["main", "master"];

    public static ReviewBaseModel? Resolve(GitRepository repository, string defaultBase, string? branch)
    {
        var head = repository.HeadSha();
        if (head is null)
        {
            return null;
        }

        foreach (var candidate in Candidates(repository, defaultBase, branch).Distinct(StringComparer.Ordinal))
        {
            var commit = Exists(repository, candidate);
            var mergeBase = commit is null ? null : SingleLine(repository.Run("merge-base", head, commit));
            if (mergeBase is not null)
            {
                return new ReviewBaseModel(candidate, mergeBase);
            }
        }

        return null;
    }

    private static IEnumerable<string> Candidates(GitRepository repository, string defaultBase, string? branch)
    {
        foreach (var name in new[] { defaultBase }.Concat(Fallbacks).Where(name => name.Length > 0))
        {
            yield return Origin + name;
            if (!string.Equals(name, branch, StringComparison.Ordinal))
            {
                yield return name;
            }

            if (name == defaultBase && SingleLine(repository.Run("symbolic-ref", "-q", "--short", "refs/remotes/origin/HEAD")) is { } originHead)
            {
                yield return originHead;
            }
        }
    }

    private static string? Exists(GitRepository repository, string revision) =>
        IsPlainRevision(revision) ? SingleLine(repository.Run("rev-parse", "--verify", "-q", $"{revision}^{{commit}}")) : null;

    private static bool IsPlainRevision(string revision) => !revision.StartsWith('-') && !revision.Any(character => char.IsWhiteSpace(character) || char.IsControl(character));

    private static string? SingleLine(GitOutputModel output) =>
        output.Succeeded && output.Output.Trim() is { Length: > 0 } value && !value.Contains('\n') ? value : null;
}
