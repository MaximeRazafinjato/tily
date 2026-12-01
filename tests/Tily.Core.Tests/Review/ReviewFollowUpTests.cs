using Tily.Core.Review;
using Tily.Core.Tests.Git;
using Xunit;

namespace Tily.Core.Tests.Review;

public sealed class ReviewFollowUpTests : IDisposable
{
    private readonly GitSandbox _sandbox = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-review-follow-" + Guid.NewGuid().ToString("N"));
    private readonly ReviewService _service;
    private readonly ReviewAgentRemarks _agent;
    private readonly string _root;
    private readonly string _id;

    public ReviewFollowUpTests()
    {
        var states = new ReviewStateRepository(_data);
        _service = new ReviewService(_sandbox.Runner, states, () => "develop");
        _agent = new ReviewAgentRemarks(_sandbox.Runner, states);
        _sandbox.Write("a.txt", "un\ndeux\n");
        _sandbox.Git("add", ".");
        _sandbox.Git("commit", "-q", "-m", "base");
        _sandbox.Git("branch", "develop");
        _sandbox.Git("checkout", "-q", "-b", "feat/suivi");
        _sandbox.Write("a.txt", "un\ncible\ntrois\n");
        _root = _service.Open(_sandbox.Work, ReviewScope.Branch).Root;
        _id = _service.AddComment(_root, "a.txt", 2, 0, "Renommer.")!.Comments.Single().Id;
        var message = _service.Compose(_root);
        _service.MarkSent(_root, message.Ids, message.Tree);
    }

    [Fact]
    public void Open_WhenLineUnchanged_ThenRemarkUntouched()
    {
        var fate = Remark().Fate;

        Assert.Equal(ReviewCommentFate.Untouched, fate);
    }

    [Fact]
    public void Open_WhenLinesInsertedAbove_ThenRemarkFollowsItsLine()
    {
        _sandbox.Write("a.txt", "zéro\nun bis\nun\ncible\ntrois\n");

        var remark = Remark();

        Assert.Equal((4, ReviewCommentFate.Untouched), (remark.Line, remark.Fate));
    }

    [Fact]
    public void Open_WhenLineEdited_ThenRemarkChanged()
    {
        _sandbox.Write("a.txt", "un\ncible renommée\ntrois\n");

        var fate = Remark().Fate;

        Assert.Equal(ReviewCommentFate.Changed, fate);
    }

    [Fact]
    public void Reply_WhenAgentAnswers_ThenRemarkAnswered()
    {
        _agent.Reply(_sandbox.Work, _id, "Renommée en « valeur ».");

        var remark = Remark();

        Assert.Equal((ReviewCommentFate.Answered, "Renommée en « valeur »."), (remark.Fate, remark.Reply));
    }

    [Fact]
    public void List_WhenRemarkSent_ThenAgentSeesItWithItsLines()
    {
        var remark = _agent.List(_sandbox.Work).Remarks.Single();

        Assert.Equal((_id, "a.txt", 2, "cible"), (remark.Id, remark.Path, remark.Line, remark.Lines.Single()));
    }

    [Fact]
    public void Reply_WhenRemarkUnknown_ThenRefusedInFrench()
    {
        var failure = Assert.Throws<ReviewException>(() => _agent.Reply(_sandbox.Work, "inconnue", "Fait."));

        Assert.StartsWith("Remarque « inconnue » introuvable", failure.Message);
    }

    [Fact]
    public void Reply_WhenRemarkResolved_ThenRefused()
    {
        _service.ResolveComment(_root, _id, true);

        Assert.Throws<ReviewException>(() => _agent.Reply(_sandbox.Work, _id, "Fait."));
    }

    [Fact]
    public void ResendComment_WhenAnswered_ThenDraftAgainWithoutReply()
    {
        _agent.Reply(_sandbox.Work, _id, "Fait.");
        _service.Open(_sandbox.Work, ReviewScope.Branch);

        var remark = _service.ResendComment(_root, _id)!.Comments.Single();

        Assert.Equal((ReviewCommentStatus.Draft, (string?)null), (remark.Status, remark.Reply));
    }

    [Fact]
    public void Compose_WhenDraft_ThenMessageGivesIdAndReplyTool()
    {
        _service.ResendComment(_root, _id);

        var text = _service.Compose(_root).Text;

        Assert.Contains($"1. a.txt, ligne 2 (remarque {_id}) :", text);
    }

    private ReviewCommentModel Remark() => _service.Open(_sandbox.Work, ReviewScope.Branch).Comments.Single();

    public void Dispose()
    {
        _sandbox.Dispose();
        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, true);
        }
    }
}
