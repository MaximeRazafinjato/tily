using Tily.Core.Review;
using Tily.Core.Tests.Git;
using Xunit;

namespace Tily.Core.Tests.Review;

public sealed class ReviewReviewerTests : IDisposable
{
    private readonly GitSandbox _sandbox = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-review-reviewer-" + Guid.NewGuid().ToString("N"));
    private readonly ReviewService _service;
    private readonly ReviewAgentRemarks _agent;
    private readonly string _root;

    public ReviewReviewerTests()
    {
        var states = new ReviewStateRepository(_data);
        _service = new ReviewService(_sandbox.Runner, states, () => "develop");
        _agent = new ReviewAgentRemarks(_sandbox.Runner, states);
        _sandbox.Write("a.txt", "un\ndeux\n");
        _sandbox.Git("add", ".");
        _sandbox.Git("commit", "-q", "-m", "base");
        _sandbox.Git("branch", "develop");
        _sandbox.Git("checkout", "-q", "-b", "feat/relecture");
        _sandbox.Write("a.txt", "un\ncible\ntrois\n");
        _root = _service.Open(_sandbox.Work, ReviewScope.Branch).Root;
    }

    [Fact]
    public void Suggest_WhenFileExists_ThenSuggestionNeitherDraftNorSentToClaude()
    {
        _agent.Suggest(_sandbox.Work, "a.txt", 2, 0, "Valeur non vérifiée.");

        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);

        Assert.Equal((ReviewCommentStatus.Suggested, "cible", 0, 0), (summary.Comments.Single().Status, summary.Comments.Single().Anchor.Single(), summary.DraftCount, _agent.List(_sandbox.Work).Remarks.Count));
    }

    [Fact]
    public void ResendComment_WhenSuggestionKept_ThenBecomesDraft()
    {
        var suggestion = _agent.Suggest(_sandbox.Work, "a.txt", 2, 3, "Valeur non vérifiée.");

        var summary = _service.ResendComment(_root, suggestion.Id);

        Assert.Equal((ReviewCommentStatus.Draft, 1), (summary!.Comments.Single().Status, summary.DraftCount));
    }

    [Fact]
    public void Suggest_WhenFileMissing_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<ReviewException>(() => _agent.Suggest(_sandbox.Work, "absent.txt", 1, 0, "Texte."));

        Assert.Contains("introuvable", exception.Message);
    }

    [Fact]
    public void Reviewer_WhenProjectHasInstructions_ThenPromptGivesRangeAndInstructions()
    {
        _sandbox.Write(".tily/relecteur.md", "Vérifier les migrations.\n");
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);

        var reviewer = _service.Reviewer(_root);

        Assert.True(reviewer.Prompt.Contains($"git diff {summary.From} {summary.To}") && reviewer.Prompt.EndsWith("Vérifier les migrations.") && reviewer.Command.Contains("mcp__tily__tily_review_suggest"), reviewer.Prompt);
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
