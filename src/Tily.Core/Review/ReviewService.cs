using Tily.Core.Git;

namespace Tily.Core.Review;

public sealed class ReviewService
{
    private const string LastCommitLabel = "dernier commit";
    private const string LastReviewLabel = "ma dernière revue";

    private readonly object _sync = new();
    private readonly GitRunner _runner;
    private readonly ReviewStateRepository _states;
    private readonly Func<string> _defaultBase;
    private readonly Dictionary<string, ReviewSummaryModel> _summaries = new(StringComparer.OrdinalIgnoreCase);

    public ReviewService(GitRunner runner, ReviewStateRepository states, Func<string> defaultBase)
    {
        _runner = runner;
        _states = states;
        _defaultBase = defaultBase;
    }

    public ReviewSummaryModel Open(string folder, ReviewScope scope)
    {
        var repository = GitRepository.Open(_runner, folder);
        var branch = repository.CurrentBranch();
        var state = _states.Load(repository.Root, branch);
        var to = WorkingTreeSnapshot.Take(_runner, repository);
        var (from, label, effective) = RangeStart(repository, branch, state, scope);
        var summary = new ReviewSummaryModel(repository.Root, branch, label, effective, from, to, BranchReviewReader.Files(repository, from, to, state.Seen), state.LastSentAtUtc);
        lock (_sync)
        {
            _summaries[repository.Root] = summary;
        }

        return summary;
    }

    public GitDiffModel Diff(string root, string from, string to, string path, string? oldPath) =>
        BranchReviewReader.FileDiff(GitRepository.Open(_runner, root), from, to, path, oldPath);

    public ReviewSummaryModel? MarkSeen(string root, string path, bool seen)
    {
        lock (_sync)
        {
            if (!_summaries.TryGetValue(root, out var summary) || summary.Files.FirstOrDefault(file => file.Path == path) is not { } file)
            {
                return null;
            }

            var state = _states.Load(summary.Root, summary.Branch);
            var marks = new Dictionary<string, string>(state.Seen, StringComparer.Ordinal);
            if (seen)
            {
                marks[path] = file.Blob;
            }
            else
            {
                marks.Remove(path);
            }

            _states.Save(state with { Seen = marks });
            var updated = summary with { Files = summary.Files.Select(candidate => candidate.Path == path ? candidate with { Seen = seen } : candidate).ToList() };
            _summaries[summary.Root] = updated;
            return updated;
        }
    }

    private (string From, string Label, ReviewScope Scope) RangeStart(GitRepository repository, string? branch, ReviewStateModel state, ReviewScope scope)
    {
        var head = repository.HeadSha() ?? WorkingTreeSnapshot.EmptyTree;
        if (scope == ReviewScope.Uncommitted)
        {
            return (head, LastCommitLabel, scope);
        }

        if (scope == ReviewScope.SinceReview && state.LastSentTree is { } tree)
        {
            return (tree, LastReviewLabel, scope);
        }

        return ReviewBase.Resolve(repository, _defaultBase(), branch) is { } reviewBase
            ? (reviewBase.Commit, reviewBase.Label, ReviewScope.Branch)
            : (head, LastCommitLabel, ReviewScope.Branch);
    }
}
