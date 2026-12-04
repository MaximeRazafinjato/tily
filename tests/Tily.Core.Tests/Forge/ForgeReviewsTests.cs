using System.Text.Json;
using Tily.Core.Forge;
using Xunit;

namespace Tily.Core.Tests.Forge;

public sealed class ForgeReviewsTests
{
    private const string Head = "1111111111111111111111111111111111111111";
    private const string Base = "2222222222222222222222222222222222222222";
    private static readonly ForgeRemoteModel GitHub = new(ForgeKind.GitHub, "github.com", "equipe/rachel", "https://github.com/equipe/rachel");
    private static readonly ForgeRemoteModel GitLab = new(ForgeKind.GitLab, "gitlab.com", "equipe/rachel", "https://gitlab.com/equipe/rachel");

    private static readonly ForgeReviewCommentModel Range = new("server/Export.cs", null, 14, 16, null, "Mettre « ; ».");
    private static readonly ForgeReviewCommentModel Context = new("server/Export.cs", null, 31, 31, 29, "Garde le streaming.");

    private static ForgeReviewRequestModel Review(ForgeReviewVerdict verdict, string body = "", params ForgeReviewCommentModel[] comments) => new(verdict, body, Base, Head, comments);

    [Fact]
    public void Publish_WhenGitHubApproveWithRange_ThenOneReviewWithCommitAndMultiLineComment()
    {
        var runner = FakeForgeRunner.Answering("{}");

        new ForgeReviews(runner).Publish(GitHub, ".", 63, Review(ForgeReviewVerdict.Approve, "  Très propre.  ", Range));

        using var body = JsonDocument.Parse(runner.Inputs.Single()!);
        var comment = body.RootElement.GetProperty("comments")[0];
        Assert.Equal(
            ("api --hostname github.com repos/equipe/rachel/pulls/63/reviews --method POST --input -", "APPROVE", Head, "Très propre.", 14, 16, "RIGHT"),
            (string.Join(" ", runner.Calls.Single().Arguments), body.RootElement.GetProperty("event").GetString(), body.RootElement.GetProperty("commit_id").GetString(), body.RootElement.GetProperty("body").GetString(), comment.GetProperty("start_line").GetInt32(), comment.GetProperty("line").GetInt32(), comment.GetProperty("side").GetString()));
    }

    [Fact]
    public void Publish_WhenGitHubCommentWithoutBody_ThenBodyOmitted()
    {
        var runner = FakeForgeRunner.Answering("{}");

        new ForgeReviews(runner).Publish(GitHub, ".", 63, Review(ForgeReviewVerdict.Comment, "", Context));

        using var body = JsonDocument.Parse(runner.Inputs.Single()!);
        Assert.Equal(("COMMENT", false, false), (body.RootElement.GetProperty("event").GetString(), body.RootElement.TryGetProperty("body", out _), body.RootElement.GetProperty("comments")[0].TryGetProperty("start_line", out _)));
    }

    [Fact]
    public void Publish_WhenRequestChangesWithoutBody_ThenRefusedWithoutCall()
    {
        var runner = FakeForgeRunner.Answering("{}");

        var exception = Assert.Throws<ForgeException>(() => new ForgeReviews(runner).Publish(GitHub, ".", 63, Review(ForgeReviewVerdict.RequestChanges, " ", Range)));

        Assert.Equal(("Expliquez en quelques mots les modifications demandées.", 0), (exception.Message, runner.Calls.Count));
    }

    [Fact]
    public void Publish_WhenNothingToComment_ThenRefusedWithoutCall()
    {
        var runner = FakeForgeRunner.Answering("{}");

        Assert.Throws<ForgeException>(() => new ForgeReviews(runner).Publish(GitHub, ".", 63, Review(ForgeReviewVerdict.Comment)));

        Assert.Empty(runner.Calls);
    }

    [Fact]
    public void Publish_WhenGitHubRefusesOwnPullRequest_ThenExplainedInFrench()
    {
        var runner = new FakeForgeRunner(_ => new ForgeOutputModel(1, "{\"message\":\"Unprocessable Entity\",\"errors\":[\"Can not approve your own pull request\"]}", "gh: Unprocessable Entity (HTTP 422)"));

        var exception = Assert.Throws<ForgeException>(() => new ForgeReviews(runner).Publish(GitHub, ".", 63, Review(ForgeReviewVerdict.Approve)));

        Assert.Contains("votre propre PR", exception.Message);
    }

    [Fact]
    public void Publish_WhenGitLabApprove_ThenDraftNotesWithPositionsBulkPublishThenApprove()
    {
        var runner = new FakeForgeRunner(arguments => new ForgeOutputModel(0, arguments[1].EndsWith("/12", StringComparison.Ordinal) ? $"{{\"diff_refs\":{{\"base_sha\":\"{Base}\",\"start_sha\":\"{Base}\",\"head_sha\":\"{Head}\"}}}}" : "{}", string.Empty));

        new ForgeReviews(runner).Publish(GitLab, ".", 12, Review(ForgeReviewVerdict.Approve, "Bien.", Context));

        var paths = runner.Calls.Select(call => call.Arguments[1]).ToList();
        using var note = JsonDocument.Parse(runner.Inputs[1]!);
        var position = note.RootElement.GetProperty("position");
        Assert.Equal(
            ("projects/equipe%2Frachel/merge_requests/12|…/draft_notes|…/draft_notes|…/draft_notes/bulk_publish|…/approve", 31, 29, Head),
            (string.Join("|", paths.Select(path => path.Replace("projects/equipe%2Frachel/merge_requests/12/", "…/"))), position.GetProperty("new_line").GetInt32(), position.GetProperty("old_line").GetInt32(), position.GetProperty("head_sha").GetString()));
    }

    [Fact]
    public void Publish_WhenGitLabMergeRequestMovedSinceReading_ThenRefusedBeforeAnyNote()
    {
        var runner = FakeForgeRunner.Answering($"{{\"diff_refs\":{{\"base_sha\":\"{Base}\",\"start_sha\":\"{Base}\",\"head_sha\":\"3333333333333333333333333333333333333333\"}}}}");

        var exception = Assert.Throws<ForgeException>(() => new ForgeReviews(runner).Publish(GitLab, ".", 12, Review(ForgeReviewVerdict.Comment, "", Context)));

        Assert.Equal((true, 1), (exception.Message.StartsWith("La MR a changé", StringComparison.Ordinal), runner.Calls.Count));
    }
}
