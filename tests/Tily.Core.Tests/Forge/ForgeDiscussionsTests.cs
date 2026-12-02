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
}
