using Tily.Core.Forge;
using Xunit;

namespace Tily.Core.Tests.Forge;

public sealed class ForgeDiscussionsTests
{
    private const string GitHubThreads = """
        {"data":{"repository":{"pullRequest":{"reviewThreads":{"nodes":[
          {"id":"T1","isResolved":false,"path":"src/DossiersController.cs","line":48,"comments":{"nodes":[{"author":{"login":"camille"},"body":"Plafonner pageSize à 200.","url":"https://github.com/equipe/rachel/pull/58#discussion_r1"},{"author":{"login":"moi"},"body":"D’accord.","url":"u2"}]}},
          {"id":"T2","isResolved":true,"path":"a.ts","line":null,"comments":{"nodes":[{"author":null,"body":"Réglé.","url":"u3"}]}}
        ]}}}}}
        """;

    private const string GitLabDiscussions = """
        [{"id":"d1","notes":[{"system":false,"resolvable":true,"resolved":false,"body":"Ajouter un test.","author":{"username":"alex"},"position":{"new_path":"web/list.ts","new_line":12}}]},
         {"id":"d2","notes":[{"system":true,"resolvable":false,"body":"a ajouté 1 commit","author":{"username":"moi"}}]},
         {"id":"d3","notes":[{"system":false,"resolvable":true,"resolved":true,"body":"Fait.","author":{"username":"alex"}}]}]
        """;

    private static readonly ForgeRemoteModel GitHub = new(ForgeKind.GitHub, "github.com", "equipe/rachel", "https://github.com/equipe/rachel");
    private static readonly ForgeRemoteModel GitLab = new(ForgeKind.GitLab, "gitlab.com", "equipe/rachel", "https://gitlab.com/equipe/rachel");

    [Fact]
    public void List_WhenGitHubThreads_ThenReadsPathLineNotesAndResolution()
    {
        var runner = FakeForgeRunner.Answering(GitHubThreads);

        var threads = new ForgeDiscussions(runner).List(GitHub, ".", 58);

        var first = threads[0];
        Assert.Equal(
            ("src/DossiersController.cs", 48, false, "camille: Plafonner pageSize à 200.|moi: D’accord.", true, true),
            (first.Path, first.Line, first.Resolved, string.Join("|", first.Notes.Select(note => $"{note.Author}: {note.Body}")), threads[1].Resolved, runner.Calls.Single().Arguments.Contains("number=58")));
    }

    [Fact]
    public void List_WhenGitLabDiscussions_ThenSystemNotesSkippedAndPositionRead()
    {
        var threads = new ForgeDiscussions(FakeForgeRunner.Answering(GitLabDiscussions)).List(GitLab, ".", 12);

        Assert.Equal(("d1,d3", "web/list.ts", 12, false, true), (string.Join(",", threads.Select(thread => thread.Id)), threads[0].Path, threads[0].Line, threads[0].Resolved, threads[1].Resolved));
    }

    [Fact]
    public void List_WhenGitHubAnswerHasNoThreads_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<ForgeException>(() => new ForgeDiscussions(FakeForgeRunner.Answering("{\"data\":{}}")).List(GitHub, ".", 58));

        Assert.Contains("illisible", exception.Message);
    }
    [Fact]
    public void Reply_WhenGitHub_ThenGraphQlMutationWithRawFields()
    {
        var runner = FakeForgeRunner.Answering("{\"data\":{}}");

        new ForgeDiscussions(runner).Reply(GitHub, ".", 58, "T1", "  @camille Fait : plafonné à 200.\n  ");

        var arguments = runner.Calls.Single().Arguments.ToList();
        Assert.Contains(arguments, argument => argument.StartsWith("query=mutation", StringComparison.Ordinal) && argument.Contains("addPullRequestReviewThreadReply"));
        Assert.Equal(("thread=T1", "body=@camille Fait : plafonné à 200."), (arguments[arguments.IndexOf("thread=T1")], arguments.Single(argument => argument.StartsWith("body=", StringComparison.Ordinal))));
        Assert.Equal("-f", arguments[arguments.IndexOf("thread=T1") - 1]);
    }

    [Fact]
    public void Resolve_WhenGitLab_ThenPutResolvedOnDiscussion()
    {
        var runner = FakeForgeRunner.Answering("{}");

        new ForgeDiscussions(runner).Resolve(GitLab, ".", 12, "d1");

        Assert.Equal("api projects/equipe%2Frachel/merge_requests/12/discussions/d1 --hostname gitlab.com --method PUT -F resolved=true", string.Join(" ", runner.Calls.Single().Arguments));
    }

    [Fact]
    public void Reply_WhenGitLab_ThenPostNote()
    {
        var runner = FakeForgeRunner.Answering("{}");

        new ForgeDiscussions(runner).Reply(GitLab, ".", 12, "d1", "Test ajouté.");

        Assert.Equal("api projects/equipe%2Frachel/merge_requests/12/discussions/d1/notes --hostname gitlab.com --method POST -f body=Test ajouté.", string.Join(" ", runner.Calls.Single().Arguments));
    }

    [Theory]
    [InlineData(58, "T1", "  ", "Écrivez une réponse")]
    [InlineData(0, "T1", "ok", "Numéro de MR invalide")]
    [InlineData(58, "--jq", "ok", "Discussion invalide")]
    [InlineData(58, "T 1", "ok", "Discussion invalide")]
    public void Reply_WhenInvalid_ThenRefusedInFrenchWithoutCall(int number, string discussion, string body, string expected)
    {
        var runner = FakeForgeRunner.Answering("{}");

        var exception = Assert.Throws<ForgeException>(() => new ForgeDiscussions(runner).Reply(GitHub, ".", number, discussion, body));

        Assert.Equal((true, 0), (exception.Message.StartsWith(expected, StringComparison.Ordinal), runner.Calls.Count));
    }
}
