using Tily.Core.Git;
using Tily.Core.Review;
using Tily.Core.Tests.Git;
using Xunit;

namespace Tily.Core.Tests.Review;

public sealed class ReviewServiceTests : IDisposable
{
    private readonly GitSandbox _sandbox = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-review-" + Guid.NewGuid().ToString("N"));
    private readonly ReviewService _service;

    public ReviewServiceTests()
    {
        _service = new ReviewService(_sandbox.Runner, new ReviewStateRepository(_data), () => "develop");
        _sandbox.Write("a.txt", "un\ndeux\n");
        _sandbox.Write("ancien nom.txt", "contenu stable\nsur plusieurs lignes\npour le renommage\n");
        _sandbox.Git("add", ".");
        _sandbox.Git("commit", "-q", "-m", "base");
        _sandbox.Git("branch", "develop");
        _sandbox.Git("checkout", "-q", "-b", "feat/revue");
        _sandbox.Write("b.txt", "ajouté par la branche\n");
        _sandbox.Git("add", ".");
        _sandbox.Git("commit", "-q", "-m", "branche");
        _sandbox.Write("a.txt", "un\ndeux modifié\ntrois\n");
        _sandbox.Write("c é.txt", "non suivi\n");
    }

    [Fact]
    public void Open_WhenBranchHasCommittedAndWorkingChanges_ThenListsAllAgainstBase()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);

        Assert.Equal(["a.txt", "b.txt", "c é.txt"], summary.Files.Select(file => file.Path));
    }

    [Fact]
    public void Open_WhenTurnScope_ThenListsOnlyTheTurnFilesWithItsLabel()
    {
        var before = WorkingTreeSnapshot.Take(_sandbox.Runner, _sandbox.Repository);
        _sandbox.Write("d.txt", "écrit pendant le tour\n");
        var after = WorkingTreeSnapshot.Take(_sandbox.Runner, _sandbox.Repository);

        var summary = _service.Open(_sandbox.Work, ReviewScope.Turn, new ReviewTurnRangeModel(before, after, "tour 3"));

        Assert.Equal(("d.txt", "tour 3", ReviewScope.Turn), (string.Join(",", summary.Files.Select(file => file.Path)), summary.BaseLabel, summary.Scope));
    }

    [Fact]
    public void Status_WhenFileSeenAndDraftAdded_ThenCountsWithoutReplacingOpenReview()
    {
        var turn = _service.Open(_sandbox.Work, ReviewScope.Uncommitted);
        _service.MarkSeen(turn.Root, "a.txt", true);
        _service.AddComment(turn.Root, "a.txt", 2, 0, "Renommer.");

        var status = _service.Status(_sandbox.Work);

        Assert.Equal((new ReviewStatusModel(3, 1, 1, 0, 0), 1), (status, _service.Compose(turn.Root).Ids.Count));
    }

    [Fact]
    public void AddComment_WhenTurnScope_ThenAnchoredOnTheTurnVersion()
    {
        var before = WorkingTreeSnapshot.Take(_sandbox.Runner, _sandbox.Repository);
        _sandbox.Write("d.txt", "ligne du tour\n");
        var after = WorkingTreeSnapshot.Take(_sandbox.Runner, _sandbox.Repository);
        _sandbox.Write("d.txt", "ajout plus récent\nligne du tour\n");
        var summary = _service.Open(_sandbox.Work, ReviewScope.Turn, new ReviewTurnRangeModel(before, after, "tour 1"));

        var comment = _service.AddComment(summary.Root, "d.txt", 1, 0, "À vérifier.")!.Comments.Single();

        Assert.Equal(("ligne du tour", 2), (comment.Anchor.Single(), comment.Line));
    }

    [Fact]
    public void MarkSent_WhenTurnScope_ThenSinceReviewStartUnchanged()
    {
        var first = _service.Open(_sandbox.Work, ReviewScope.Branch);
        _service.MarkSent(first.Root, [], first.To);
        var before = WorkingTreeSnapshot.Take(_sandbox.Runner, _sandbox.Repository);
        _sandbox.Write("d.txt", "tour\n");
        var after = WorkingTreeSnapshot.Take(_sandbox.Runner, _sandbox.Repository);
        var turn = _service.Open(_sandbox.Work, ReviewScope.Turn, new ReviewTurnRangeModel(before, after, "tour 1"));

        _service.MarkSent(turn.Root, [], turn.To);

        Assert.Equal(first.To, _service.Open(_sandbox.Work, ReviewScope.SinceReview).From);
    }

    [Fact]
    public void Open_WhenTurnTreeNotAnObjectId_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<GitCommandException>(() => _service.Open(_sandbox.Work, ReviewScope.Turn, new ReviewTurnRangeModel("HEAD; calc", "HEAD", "tour 1")));

        Assert.Contains("invalide", exception.Message);
    }

    [Fact]
    public void Open_WhenBaseFound_ThenLabelNamesIt()
    {
        var label = _service.Open(_sandbox.Work, ReviewScope.Branch).BaseLabel;

        Assert.Equal("develop", label);
    }

    [Fact]
    public void Open_WhenUncommittedScope_ThenOnlyWorkingChanges()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Uncommitted);

        Assert.Equal(["a.txt", "c é.txt"], summary.Files.Select(file => file.Path));
    }

    [Fact]
    public void Open_WhenFileModified_ThenCountsAddedAndRemovedLines()
    {
        var file = _service.Open(_sandbox.Work, ReviewScope.Branch).Files.Single(candidate => candidate.Path == "a.txt");

        Assert.Equal((2, 1), (file.Added, file.Removed));
    }

    [Fact]
    public void Open_WhenSnapshotTaken_ThenIndexAndStatusUntouched()
    {
        var before = _sandbox.Git("status", "--porcelain");

        _service.Open(_sandbox.Work, ReviewScope.Branch);

        Assert.Equal(before, _sandbox.Git("status", "--porcelain"));
    }

    [Fact]
    public void Open_WhenFileRenamed_ThenOldPathKept()
    {
        _sandbox.Git("mv", "ancien nom.txt", "nouveau nom.txt");

        var file = _service.Open(_sandbox.Work, ReviewScope.Branch).Files.Single(candidate => candidate.Path == "nouveau nom.txt");

        Assert.Equal(("R", "ancien nom.txt"), (file.Status, file.OldPath));
    }

    [Fact]
    public void MarkSeen_WhenReopenedWithoutChange_ThenFileStillSeen()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);
        _service.MarkSeen(summary.Root, "a.txt", true);

        var reopened = new ReviewService(_sandbox.Runner, new ReviewStateRepository(_data), () => "develop").Open(_sandbox.Work, ReviewScope.Branch);

        Assert.True(reopened.Files.Single(file => file.Path == "a.txt").Seen);
    }

    [Fact]
    public void MarkSeen_WhenFileChangedAfterward_ThenNoLongerSeen()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);
        _service.MarkSeen(summary.Root, "a.txt", true);
        _sandbox.Write("a.txt", "un\ndeux modifié encore\n");

        var reopened = _service.Open(_sandbox.Work, ReviewScope.Branch);

        Assert.False(reopened.Files.Single(file => file.Path == "a.txt").Seen);
    }

    [Fact]
    public void MarkSeen_WhenFileSeen_ThenRemainingLinesExcludeIt()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);

        var updated = _service.MarkSeen(summary.Root, "a.txt", true);

        Assert.Equal(summary.RemainingLines - 3, updated?.RemainingLines);
    }

    [Fact]
    public void Diff_WhenFileModified_ThenHunkShowsRangeChange()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);

        var diff = _service.Diff(summary.Root, summary.From, summary.To, "a.txt", null);

        Assert.Equal(["deux", "deux modifié", "trois"], diff.Hunks.Single().Lines.Where(line => line.Kind != GitDiffLineKind.Context).Select(line => line.Text));
    }

    [Fact]
    public void Diff_WhenObjectIdInvalid_ThenRefusedInFrench()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);

        var failure = Assert.Throws<GitCommandException>(() => _service.Diff(summary.Root, "--output=x", summary.To, "a.txt", null));

        Assert.StartsWith("Identifiant d’objet Git invalide", failure.Message);
    }

    public void Dispose()
    {
        _sandbox.Dispose();
        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, true);
        }
    }
}
