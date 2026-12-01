using Tily.Core.Review;
using Tily.Core.Tests.Git;
using Xunit;

namespace Tily.Core.Tests.Review;

public sealed class ReviewCommentsTests : IDisposable
{
    private readonly GitSandbox _sandbox = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-review-comments-" + Guid.NewGuid().ToString("N"));
    private readonly ReviewService _service;
    private readonly ReviewSummaryModel _summary;

    public ReviewCommentsTests()
    {
        _service = new ReviewService(_sandbox.Runner, new ReviewStateRepository(_data), () => "develop");
        _sandbox.Write("a.txt", "un\ndeux\ntrois\n");
        _sandbox.Write("b.txt", "stable\n");
        _sandbox.Git("add", ".");
        _sandbox.Git("commit", "-q", "-m", "base");
        _sandbox.Git("branch", "develop");
        _sandbox.Git("checkout", "-q", "-b", "feat/remarques");
        _sandbox.Write("a.txt", "un\ndeux modifié\ntrois\nquatre\n");
        _sandbox.Write("b.txt", "stable modifié\n");
        _summary = _service.Open(_sandbox.Work, ReviewScope.Branch);
    }

    [Fact]
    public void AddComment_WhenLineGiven_ThenDraftKeepsAnchoredLine()
    {
        var comment = _service.AddComment(_summary.Root, "a.txt", 2, 0, "  Nommer mieux.  ")!.Comments.Single();

        Assert.Equal(("Nommer mieux.", ReviewCommentStatus.Draft, "deux modifié"), (comment.Text, comment.Status, comment.Anchor.Single()));
    }

    [Fact]
    public void AddComment_WhenTextEmpty_ThenRefusedInFrench()
    {
        var failure = Assert.Throws<ReviewException>(() => _service.AddComment(_summary.Root, "a.txt", 2, 0, "   "));

        Assert.StartsWith("Remarque vide", failure.Message);
    }

    [Fact]
    public void AddComment_WhenRangeReversed_ThenRefused()
    {
        Assert.Throws<ReviewException>(() => _service.AddComment(_summary.Root, "a.txt", 3, 2, "Plage"));
    }

    [Fact]
    public void Compose_WhenDrafts_ThenMessageListsThemByFileAndLine()
    {
        var second = _service.AddComment(_summary.Root, "b.txt", 1, 0, "Deuxième fichier.")!.Comments.Single().Id;
        var first = _service.AddComment(_summary.Root, "a.txt", 2, 4, "Plage de lignes.")!.Comments.Single(comment => comment.Id != second).Id;

        var text = _service.Compose(_summary.Root).Text;

        Assert.Contains($"1. a.txt, lignes 2 à 4 (remarque {first}) :\n   > deux modifié\n   > trois\n   > quatre\n   Plage de lignes.\n\n2. b.txt, ligne 1 (remarque {second}) :", text);
    }

    [Fact]
    public void Compose_WhenNoDraft_ThenRefusedInFrench()
    {
        var failure = Assert.Throws<ReviewException>(() => _service.Compose(_summary.Root));

        Assert.StartsWith("Aucune remarque en brouillon", failure.Message);
    }

    [Fact]
    public void MarkSent_WhenComposed_ThenDraftsBecomeSent()
    {
        _service.AddComment(_summary.Root, "a.txt", 2, 0, "Remarque.");
        var message = _service.Compose(_summary.Root);

        var comments = _service.MarkSent(_summary.Root, message.Ids, message.Tree)!.Comments;

        Assert.All(comments, comment => Assert.Equal(ReviewCommentStatus.Sent, comment.Status));
    }

    [Fact]
    public void MarkSent_WhenFileChangedAfterward_ThenSinceReviewListsOnlyIt()
    {
        _service.AddComment(_summary.Root, "a.txt", 2, 0, "Remarque.");
        var message = _service.Compose(_summary.Root);
        _service.MarkSent(_summary.Root, message.Ids, message.Tree);
        _sandbox.Write("a.txt", "un\ndeux corrigé\ntrois\nquatre\n");

        var files = _service.Open(_sandbox.Work, ReviewScope.SinceReview).Files;

        Assert.Equal(["a.txt"], files.Select(file => file.Path));
    }

    [Fact]
    public void DeleteComment_WhenDraft_ThenRemovedAndPersisted()
    {
        var id = _service.AddComment(_summary.Root, "a.txt", 2, 0, "À retirer.")!.Comments.Single().Id;
        _service.DeleteComment(_summary.Root, id);

        var reopened = new ReviewService(_sandbox.Runner, new ReviewStateRepository(_data), () => "develop").Open(_sandbox.Work, ReviewScope.Branch);

        Assert.Empty(reopened.Comments);
    }

    [Fact]
    public void EditComment_WhenDraft_ThenTextReplaced()
    {
        var id = _service.AddComment(_summary.Root, "a.txt", 2, 0, "Avant.")!.Comments.Single().Id;

        var text = _service.EditComment(_summary.Root, id, "Après.")!.Comments.Single().Text;

        Assert.Equal("Après.", text);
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
