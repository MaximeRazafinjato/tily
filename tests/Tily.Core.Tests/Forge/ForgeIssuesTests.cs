using Tily.Core.Forge;
using Xunit;

namespace Tily.Core.Tests.Forge;

public sealed class ForgeIssuesTests
{
    private const string GitHubIssues = """
        [{"number":142,"title":"Pagination de la liste des dossiers","body":"La liste charge 5 000 lignes.","url":"https://github.com/equipe/rachel/issues/142","labels":[{"name":"front"},{"name":"perf"}]}]
        """;

    private const string GitLabIssues = """
        [{"iid":139,"title":"Pagination des notifications","description":"Trop lent.","web_url":"https://gitlab.com/equipe/rachel/-/issues/139","labels":["front"]}]
        """;

    private static readonly ForgeRemoteModel GitHub = new(ForgeKind.GitHub, "github.com", "equipe/rachel", "https://github.com/equipe/rachel");
    private static readonly ForgeRemoteModel GitLab = new(ForgeKind.GitLab, "gitlab.com", "equipe/rachel", "https://gitlab.com/equipe/rachel");

    [Fact]
    public void List_WhenGitHubAndMine_ThenAsksAssignedOpenIssuesAndReadsThem()
    {
        var runner = FakeForgeRunner.Answering(GitHubIssues);

        var issue = new ForgeIssues(runner).List(GitHub, ".", true, "  pagination ").Single();

        var arguments = string.Join(" ", runner.Calls.Single().Arguments);
        Assert.Equal(
            ("issue list --repo github.com/equipe/rachel --state open --limit 30 --json number,title,body,url,labels --assignee @me --search pagination", 142, "front,perf"),
            (arguments, issue.Number, string.Join(",", issue.Labels)));
    }

    [Fact]
    public void List_WhenGitLabAndAll_ThenReadsIidDescriptionAndWebUrl()
    {
        var runner = FakeForgeRunner.Answering(GitLabIssues);

        var issue = new ForgeIssues(runner).List(GitLab, ".", false, null).Single();

        Assert.Equal(
            ("projects/equipe%2Frachel/issues?state=opened&per_page=30&order_by=updated_at&sort=desc&scope=all", 139, "Trop lent.", "https://gitlab.com/equipe/rachel/-/issues/139"),
            (runner.Calls.Single().Arguments[1], issue.Number, issue.Body, issue.Url));
    }

    [Fact]
    public void List_WhenAnswerIsNotAList_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<ForgeException>(() => new ForgeIssues(FakeForgeRunner.Answering("{\"message\":\"Not Found\"}")).List(GitHub, ".", true, null));

        Assert.Contains("illisible", exception.Message);
    }

    [Fact]
    public void List_WhenCliFails_ThenRefusedWithForgeError()
    {
        var runner = new FakeForgeRunner(_ => new ForgeOutputModel(1, string.Empty, "gh: To get started with GitHub CLI, please run: gh auth login"));

        var exception = Assert.Throws<ForgeException>(() => new ForgeIssues(runner).List(GitHub, ".", true, null));

        Assert.False(string.IsNullOrWhiteSpace(exception.Message));
    }
}
