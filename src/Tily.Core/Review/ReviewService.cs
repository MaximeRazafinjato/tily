using Tily.Core.Forge;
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

    public ReviewSummaryModel Open(string folder, ReviewScope scope, ReviewTurnRangeModel? turn = null, ReviewMergeRequestModel? mergeRequest = null)
    {
        if (scope == ReviewScope.MergeRequest)
        {
            return OpenMergeRequest(folder, MergeRequestReviewRefs.Require(mergeRequest));
        }

        var repository = GitRepository.Open(_runner, folder);
        var branch = repository.CurrentBranch();
        var state = _states.Load(repository.Root, branch);
        var to = scope == ReviewScope.Turn ? ObjectId(RequireTurn(turn).To) : WorkingTreeSnapshot.Take(_runner, repository);
        var (from, label, effective) = scope == ReviewScope.Turn ? (ObjectId(turn!.From), turn.Label, ReviewScope.Turn) : RangeStart(repository, branch, state, scope);
        var followed = state.Comments.Select(comment => ReviewComments.Follow(comment, repository.Root)).ToList();
        if (followed.Zip(state.Comments).Any(pair => pair.First.Line != pair.Second.Line))
        {
            _states.Save(state with { Comments = followed.Select(comment => comment with { Fate = ReviewCommentFate.None }).ToList() });
        }

        var summary = new ReviewSummaryModel(repository.Root, branch, label, effective, from, to, BranchReviewReader.Files(repository, from, to, state.Seen), state.LastSentAtUtc) { Comments = followed };
        lock (_sync)
        {
            _summaries[repository.Root] = summary;
        }

        return summary;
    }

    private ReviewSummaryModel OpenMergeRequest(string folder, ReviewMergeRequestModel mergeRequest)
    {
        var repository = GitRepository.Open(_runner, folder);
        var (from, to) = MergeRequestReviewRefs.Fetch(repository, mergeRequest);
        var state = _states.Load(repository.Root, MergeRequestReviewRefs.StateKey(mergeRequest));
        var summary = new ReviewSummaryModel(repository.Root, state.Branch, mergeRequest.Target, ReviewScope.MergeRequest, from, to, BranchReviewReader.Files(repository, from, to, state.Seen), state.LastSentAtUtc)
        {
            Comments = state.Comments,
            MergeRequest = mergeRequest
        };
        lock (_sync)
        {
            _summaries[repository.Root] = summary;
        }

        return summary;
    }

    public ReviewSummaryModel? AddComment(string root, string path, int line, int endLine, string? text)
    {
        var body = ReviewComments.RequireText(text);
        var (first, last) = ReviewComments.RequireRange(line, endLine);
        var file = GitNames.RequireRelativePath(path);
        return Change(root, (summary, state) => state with
        {
            Comments = [.. state.Comments, new ReviewCommentModel(Guid.NewGuid().ToString("N")[..12], file, first, last, body, ReviewCommentStatus.Draft, DateTime.UtcNow) { Anchor = AnchorIn(summary, file, first, last) }]
        });
    }

    public ReviewSummaryModel? EditComment(string root, string id, string? text)
    {
        var body = ReviewComments.RequireText(text);
        return Change(root, (_, state) => state with { Comments = state.Comments.Select(comment => comment.Id == id ? comment with { Text = body } : comment).ToList() });
    }

    public ReviewSummaryModel? DeleteComment(string root, string id) =>
        Change(root, (_, state) => state with { Comments = state.Comments.Where(comment => comment.Id != id).ToList() });

    public ReviewSummaryModel? ResolveComment(string root, string id, bool resolved) =>
        Change(root, (_, state) => state with
        {
            Comments = state.Comments.Select(comment => comment.Id == id && comment.Status != ReviewCommentStatus.Draft ? comment with { Status = resolved ? ReviewCommentStatus.Resolved : ReviewCommentStatus.Sent } : comment).ToList()
        });

    public ReviewSummaryModel? ResendComment(string root, string id) =>
        Change(root, (_, state) => state with
        {
            Comments = state.Comments.Select(comment => comment.Id == id ? comment with { Status = ReviewCommentStatus.Draft, Reply = null, RepliedAtUtc = null } : comment).ToList()
        });

    public ReviewStatusModel Status(string folder)
    {
        var repository = GitRepository.Open(_runner, folder);
        var branch = repository.CurrentBranch();
        var state = _states.Load(repository.Root, branch);
        var (from, _, _) = RangeStart(repository, branch, state, ReviewScope.Branch);
        var files = BranchReviewReader.Files(repository, from, WorkingTreeSnapshot.Take(_runner, repository), state.Seen);
        return new ReviewStatusModel(
            files.Count,
            files.Count(file => file.Seen),
            state.Comments.Count(comment => comment.Status == ReviewCommentStatus.Draft),
            state.Comments.Count(comment => comment.Status == ReviewCommentStatus.Sent),
            state.Comments.Count(comment => comment.Status == ReviewCommentStatus.Suggested));
    }

    public ReviewReviewerModel Reviewer(string root)
    {
        lock (_sync)
        {
            return _summaries.TryGetValue(root, out var summary) ? ReviewReviewer.For(summary) : throw new ReviewException("Revue introuvable : rouvrez-la.");
        }
    }

    public ReviewMessageModel Compose(string root)
    {
        lock (_sync)
        {
            return _summaries.TryGetValue(root, out var summary) ? ReviewComments.Compose(summary) : throw new ReviewException("Revue introuvable : rouvrez-la.");
        }
    }

    public ReviewPublicationModel Publication(string root)
    {
        ReviewSummaryModel summary;
        lock (_sync)
        {
            summary = _summaries.TryGetValue(root, out var found) && found.Scope == ReviewScope.MergeRequest ? found : throw new ReviewException("Revue de MR introuvable : rouvrez-la.");
        }

        var repository = GitRepository.Open(_runner, summary.Root);
        var drafts = summary.Comments.Where(comment => comment.Status == ReviewCommentStatus.Draft).OrderBy(comment => comment.Path, StringComparer.Ordinal).ThenBy(comment => comment.Line).ToList();
        var comments = drafts.Select(comment =>
        {
            var file = summary.Files.FirstOrDefault(candidate => candidate.Path == comment.Path) ?? throw new ReviewException($"« {comment.Path} » n’est plus dans la MR : retirez sa remarque.");
            var line = BranchReviewReader.FileDiff(repository, summary.From, summary.To, file.Path, file.OldPath).Hunks.SelectMany(hunk => hunk.Lines).FirstOrDefault(candidate => candidate.New == comment.EndLine)
                ?? throw new ReviewException($"La remarque sur {comment.Path}:{comment.EndLine} est hors du diff de la MR : replacez-la.");
            return new ForgeReviewCommentModel(file.Path, file.OldPath, comment.Line, comment.EndLine, line.Kind == GitDiffLineKind.Context ? line.Old : null, comment.Text);
        }).ToList();
        return new ReviewPublicationModel(summary.From, summary.To, drafts.Select(comment => comment.Id).ToList(), comments);
    }

    public ReviewSummaryModel? MarkSent(string root, IReadOnlyCollection<string> ids, string tree)
    {
        BranchReviewReader.RequireObject(tree);
        var now = DateTime.UtcNow;
        return Change(root, (summary, state) => state with
        {
            Comments = state.Comments.Select(comment => ids.Contains(comment.Id) && comment.Status == ReviewCommentStatus.Draft ? comment with { Status = ReviewCommentStatus.Sent, SentAtUtc = now } : comment).ToList(),
            LastSentTree = summary.OnTrees ? state.LastSentTree : tree,
            LastSentAtUtc = summary.OnTrees ? state.LastSentAtUtc : now
        });
    }

    private IReadOnlyList<string> AnchorIn(ReviewSummaryModel summary, string file, int first, int last)
    {
        if (!summary.OnTrees)
        {
            return ReviewComments.AnchorOf(summary.Root, file, first, last);
        }

        var content = GitRepository.Open(_runner, summary.Root).Run("show", $"{summary.To}:{file}");
        return content.Succeeded ? ReviewComments.AnchorOfLines(content.Output.Replace("\r\n", "\n").Split('\n'), first, last) : [];
    }

    private ReviewSummaryModel? Change(string root, Func<ReviewSummaryModel, ReviewStateModel, ReviewStateModel> change)
    {
        lock (_sync)
        {
            if (!_summaries.TryGetValue(root, out var summary))
            {
                return null;
            }

            var updated = change(summary, _states.Load(summary.Root, summary.Branch));
            _states.Save(updated);
            var result = summary with { Comments = summary.Scope == ReviewScope.MergeRequest ? updated.Comments : updated.Comments.Select(comment => ReviewComments.Follow(comment, summary.Root)).ToList(), LastSentAtUtc = updated.LastSentAtUtc };
            _summaries[summary.Root] = result;
            return result;
        }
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

    private static ReviewTurnRangeModel RequireTurn(ReviewTurnRangeModel? turn) => turn ?? throw new GitCommandException("Tour à relire non précisé.", string.Empty);

    private static string ObjectId(string value) =>
        value.Length == 40 && value.All(Uri.IsHexDigit) ? value.ToLowerInvariant() : throw new GitCommandException("Identifiant d’arbre du tour invalide.", string.Empty);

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
