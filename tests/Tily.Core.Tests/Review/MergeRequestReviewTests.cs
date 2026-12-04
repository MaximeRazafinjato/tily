using Tily.Core.Git;
using Tily.Core.Review;
using Tily.Core.Tests.Git;
using Xunit;

namespace Tily.Core.Tests.Review;

public sealed class MergeRequestReviewTests : IDisposable
{
    private readonly GitSandbox _sandbox = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-revue-mr-" + Guid.NewGuid().ToString("N"));
    private readonly ReviewService _service;
    private readonly string _colleagueHead;

    public MergeRequestReviewTests()
    {
        _service = new ReviewService(_sandbox.Runner, new ReviewStateRepository(_data), () => "develop");
        _sandbox.CreateRemote();
        _sandbox.Commit("base", ("a.txt", "un\ndeux\n"));
        _sandbox.Git("branch", "develop");
        _sandbox.Git("push", "-q", "origin", "develop");
        _sandbox.Git("checkout", "-q", "-b", "feat/export-csv");
        _colleagueHead = _sandbox.Commit("export", ("export.cs", "const char Separator = ',';\nawait foreach (var dossier in query)\n"), ("a.txt", "un\ndeux\ntrois\n"));
        _sandbox.Git("push", "-q", "origin", "feat/export-csv:refs/pull/63/head");
        _sandbox.Git("push", "-q", "origin", "feat/export-csv:refs/merge-requests/12/head");
        _sandbox.Git("checkout", "-q", "develop");
        _sandbox.Git("branch", "-q", "-D", "feat/export-csv");
        _sandbox.Commit("ma branche", ("mien.txt", "travail en cours\n"));
        _sandbox.Write("a.txt", "modifié localement\n");
    }

    private static ReviewMergeRequestModel Pull(string kind = "github", int number = 63, string target = "develop") =>
        new(number, kind == "gitlab" ? $"!{number}" : $"#{number}", "Export CSV des dossiers", "camille", "feat/export-csv", target, "https://forge/63", kind);

    [Fact]
    public void Open_WhenGitHubPullRequest_ThenListsItsFilesAgainstTheTarget()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull());

        Assert.Equal(("a.txt,export.cs", _colleagueHead, ReviewScope.MergeRequest, "#63"), (string.Join(",", summary.Files.Select(file => file.Path)), summary.To, summary.Scope, summary.MergeRequest!.Reference));
    }

    [Fact]
    public void Open_WhenMergeRequestReviewed_ThenWorkingCopyAndBranchUntouched()
    {
        var status = _sandbox.Git("status", "--porcelain");

        _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull());

        Assert.Equal(("develop", status, "modifié localement\n"), (_sandbox.Branch(), _sandbox.Git("status", "--porcelain"), _sandbox.Read("a.txt")));
    }

    [Fact]
    public void Open_WhenGitLabMergeRequest_ThenFetchesTheMergeRequestRefIntoTilyNamespace()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull("gitlab", 12));

        Assert.Equal((_colleagueHead, _colleagueHead), (summary.To, _sandbox.Git("rev-parse", "refs/tily/revues/12/source").Trim()));
    }

    [Fact]
    public void AddComment_WhenMergeRequestScope_ThenAnchoredOnTheMergeRequestVersion()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull());

        var updated = _service.AddComment(summary.Root, "a.txt", 3, 0, "Pourquoi trois ?");

        Assert.Equal(["trois"], updated!.Comments.Single().Anchor);
    }

    [Fact]
    public void MarkSeen_WhenMergeRequestScope_ThenKeptApartFromTheBranchReview()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull());
        _service.MarkSeen(summary.Root, "a.txt", true);

        var reopened = _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull());
        var branch = _service.Open(_sandbox.Work, ReviewScope.Branch);

        Assert.Equal((true, false), (reopened.Files.Single(file => file.Path == "a.txt").Seen, branch.Files.Any(file => file.Seen)));
    }

    [Fact]
    public void Open_WhenTargetLooksLikeAnOption_ThenRefusedInFrench()
    {
        var failure = Assert.Throws<ReviewException>(() => _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull(target: "--upload-pack=x")));

        Assert.StartsWith("Branche cible invalide", failure.Message);
    }

    [Fact]
    public void Open_WhenPullRequestMissingOnOrigin_ThenRefusedInFrench()
    {
        var failure = Assert.Throws<GitCommandException>(() => _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull(number: 99)));

        Assert.Equal("Impossible de récupérer #99 depuis origin.", failure.Message);
    }

    [Fact]
    public void Publication_WhenDraftsOnAddedAndContextLines_ThenOldLineOnlyForContext()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.MergeRequest, mergeRequest: Pull());
        _service.AddComment(summary.Root, "a.txt", 2, 0, "Contexte.");
        _service.AddComment(summary.Root, "a.txt", 3, 0, "Ajoutée.");

        var publication = _service.Publication(summary.Root);

        Assert.Equal(("2:2|3:", _colleagueHead, 2), (string.Join("|", publication.Comments.Select(comment => $"{comment.EndLine}:{comment.OldLine}")), publication.Head, publication.Ids.Count));
    }

    [Fact]
    public void Publication_WhenBranchReviewOpen_ThenRefusedInFrench()
    {
        var summary = _service.Open(_sandbox.Work, ReviewScope.Branch);

        Assert.Throws<ReviewException>(() => _service.Publication(summary.Root));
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
