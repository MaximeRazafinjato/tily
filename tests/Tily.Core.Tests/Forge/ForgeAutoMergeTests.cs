using Tily.Core.Forge;
using Xunit;

namespace Tily.Core.Tests.Forge;

public sealed class ForgeAutoMergeTests
{
    private static readonly ForgeRemoteModel GitHub = new(ForgeKind.GitHub, "github.com", "equipe/rachel", "https://github.com/equipe/rachel");
    private static readonly ForgeRemoteModel GitLab = new(ForgeKind.GitLab, "gitlab.com", "equipe/rachel", "https://gitlab.com/equipe/rachel");

    private static FakeForgeRunner GitHubRunner(string repository, string pullRequest = "{\"autoMergeRequest\":null}") =>
        new(arguments => new ForgeOutputModel(0, arguments[0] == "repo" ? repository : arguments[1] == "view" ? pullRequest : string.Empty, string.Empty));

    [Fact]
    public void Read_WhenGitHubRepositoryDisallowsAutoMerge_ThenNotAllowedWithFrenchReason()
    {
        var runner = GitHubRunner("{\"autoMergeAllowed\":false,\"mergeCommitAllowed\":true}");

        var state = new ForgeAutoMerge(runner).Read(GitHub, ".", 58);

        Assert.Equal((false, false, true, 1), (state.Allowed, state.Enabled, state.Reason!.Contains("n’autorise pas"), runner.Calls.Count));
    }

    [Fact]
    public void Read_WhenGitHubPullRequestHasAutoMergeRequest_ThenEnabled()
    {
        var runner = GitHubRunner("{\"autoMergeAllowed\":true,\"mergeCommitAllowed\":true}", "{\"autoMergeRequest\":{\"mergeMethod\":\"MERGE\"}}");

        var state = new ForgeAutoMerge(runner).Read(GitHub, ".", 58);

        Assert.Equal((true, true, "pr view 58 --repo github.com/equipe/rachel --json autoMergeRequest"), (state.Allowed, state.Enabled, string.Join(" ", runner.Calls[1].Arguments)));
    }

    [Fact]
    public void Enable_WhenGitHubOnlyAllowsSquash_ThenAutoMergeBySquash()
    {
        var runner = GitHubRunner("{\"autoMergeAllowed\":true,\"mergeCommitAllowed\":false,\"squashMergeAllowed\":true,\"rebaseMergeAllowed\":true}");

        new ForgeAutoMerge(runner).Enable(GitHub, ".", 58);

        Assert.Equal("pr merge 58 --repo github.com/equipe/rachel --auto --squash", string.Join(" ", runner.Calls[1].Arguments));
    }

    [Fact]
    public void Enable_WhenGitHubDisallowsAutoMerge_ThenRefusedWithoutMerging()
    {
        var runner = GitHubRunner("{\"autoMergeAllowed\":false,\"mergeCommitAllowed\":true}");

        var exception = Assert.Throws<ForgeException>(() => new ForgeAutoMerge(runner).Enable(GitHub, ".", 58));

        Assert.Equal((true, 1), (exception.Message.Contains("Allow auto-merge"), runner.Calls.Count));
    }

    [Fact]
    public void Enable_WhenGitHubHasNothingToWaitFor_ThenExplainedInFrench()
    {
        var runner = new FakeForgeRunner(arguments => arguments[0] == "repo"
            ? new ForgeOutputModel(0, "{\"autoMergeAllowed\":true,\"mergeCommitAllowed\":true}", string.Empty)
            : new ForgeOutputModel(1, string.Empty, "GraphQL: Pull request Protected branch rules not configured for this branch (enablePullRequestAutoMerge)"));

        var exception = Assert.Throws<ForgeException>(() => new ForgeAutoMerge(runner).Enable(GitHub, ".", 58));

        Assert.Contains("n’attend aucune vérification", exception.Message);
    }

    [Fact]
    public void Disable_WhenGitHub_ThenDisableAuto()
    {
        var runner = FakeForgeRunner.Answering(string.Empty);

        new ForgeAutoMerge(runner).Disable(GitHub, ".", 58);

        Assert.Equal("pr merge 58 --repo github.com/equipe/rachel --disable-auto", string.Join(" ", runner.Calls.Single().Arguments));
    }

    [Fact]
    public void Read_WhenGitLab_ThenMergeWhenPipelineSucceedsRead()
    {
        var runner = FakeForgeRunner.Answering("{\"iid\":12,\"merge_when_pipeline_succeeds\":true}");

        var state = new ForgeAutoMerge(runner).Read(GitLab, ".", 12);

        Assert.Equal((true, true, "api projects/equipe%2Frachel/merge_requests/12 --hostname gitlab.com"), (state.Allowed, state.Enabled, string.Join(" ", runner.Calls.Single().Arguments)));
    }

    [Fact]
    public void Enable_WhenGitLab_ThenPutMergeWhenPipelineSucceeds()
    {
        var runner = FakeForgeRunner.Answering("{}");

        new ForgeAutoMerge(runner).Enable(GitLab, ".", 12);

        Assert.Equal("api projects/equipe%2Frachel/merge_requests/12/merge --hostname gitlab.com --method PUT -F merge_when_pipeline_succeeds=true", string.Join(" ", runner.Calls.Single().Arguments));
    }

    [Fact]
    public void Enable_WhenGitLabRefusesMerge_ThenExplainedInFrench()
    {
        var runner = new FakeForgeRunner(_ => new ForgeOutputModel(1, "{\"message\":\"405 Method Not Allowed\"}", "glab: 405 Method Not Allowed (HTTP 405)"));

        var exception = Assert.Throws<ForgeException>(() => new ForgeAutoMerge(runner).Enable(GitLab, ".", 12));

        Assert.Contains("pas fusionnable", exception.Message);
    }

    [Fact]
    public void Disable_WhenGitLab_ThenCancelMergeWhenPipelineSucceeds()
    {
        var runner = FakeForgeRunner.Answering("{}");

        new ForgeAutoMerge(runner).Disable(GitLab, ".", 12);

        Assert.Equal("api projects/equipe%2Frachel/merge_requests/12/cancel_merge_when_pipeline_succeeds --hostname gitlab.com --method POST", string.Join(" ", runner.Calls.Single().Arguments));
    }

    [Fact]
    public void Enable_WhenNumberInvalid_ThenRefusedWithoutCall()
    {
        var runner = FakeForgeRunner.Answering("{}");

        Assert.Throws<ForgeException>(() => new ForgeAutoMerge(runner).Enable(GitLab, ".", 0));

        Assert.Empty(runner.Calls);
    }
}
