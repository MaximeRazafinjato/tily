using Tily.Core.Files;
using Tily.Core.Tests.Git;
using Xunit;

namespace Tily.Core.Tests.Files;

public sealed class ProjectSearchTests : IDisposable
{
    private readonly GitSandbox _sandbox = new();

    public ProjectSearchTests()
    {
        _sandbox.Commit("base",
            ("src/dossiers.ts", "const pageSize = 50\nconst PageSize = 10\nexport const pageSizes = [pageSize]\n"),
            ("server/Page Request.cs", "public int PageSize { get; init; }\n"),
            ("image.bin", "pageSize\0binaire"));
        _sandbox.Write(".gitignore", "ignoré.txt\n");
        _sandbox.Write("ignoré.txt", "pageSize\n");
        _sandbox.Write("nouveau.md", "pageSize non suivi\n");
    }

    [Fact]
    public void Search_WhenText_ThenMatchesByFileIgnoringCaseAndIgnoredFiles()
    {
        var result = new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query("pagesize"));

        Assert.Equal("nouveau.md:1,server/Page Request.cs:1,src/dossiers.ts:3", Summary(result));
        Assert.Equal((5, 2, "const PageSize = 10"), (result.Total, result.Files[2].Matches[1].Line, result.Files[2].Matches[1].Text));
        Assert.Equal(Path.Combine(_sandbox.Work, "server", "Page Request.cs"), result.Files[1].Path);
    }

    [Fact]
    public void Search_WhenMatchCaseAndWholeWord_ThenOnlyExactWords()
    {
        var result = new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query("pageSize") with { MatchCase = true, WholeWord = true });

        Assert.Equal("nouveau.md:1,src/dossiers.ts:2", Summary(result));
        Assert.Equal((1, 7), (result.Files[1].Matches[0].Line, result.Files[1].Matches[0].Column));
    }

    [Fact]
    public void Search_WhenRegex_ThenPerlSyntax()
    {
        var result = new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query(@"pageSize\s*=\s*\d+") with { MatchCase = true, Regex = true });

        Assert.Equal("src/dossiers.ts:1", Summary(result));
    }

    [Fact]
    public void Search_WhenTextHasRegexCharacters_ThenLiteral()
    {
        var result = new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query("[pageSize]"));

        Assert.Equal("src/dossiers.ts:1", Summary(result));
    }

    [Fact]
    public void Search_WhenNothingFound_ThenEmpty()
    {
        var result = new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query("introuvable"));

        Assert.Equal((0, 0, false), (result.Files.Count, result.Total, result.Truncated));
    }

    [Fact]
    public void Search_WhenInvalidRegex_ThenFrenchError()
    {
        var error = Assert.Throws<ProjectSearchException>(() => new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query("(page") with { Regex = true }));

        Assert.StartsWith("Expression régulière refusée par git grep", error.Message);
    }

    [Fact]
    public void Search_WhenEmptyPatternOrNoRepository_ThenFrenchError()
    {
        var search = new ProjectSearch(_sandbox.Runner);

        Assert.Throws<ProjectSearchException>(() => search.Search(_sandbox.Work, Query("  ")));
        Assert.Contains("pas dans un dépôt Git", Assert.Throws<ProjectSearchException>(() => search.Search(Path.GetTempPath(), Query("x"))).Message);
    }

    [Fact]
    public void Parse_WhenTooManyMatches_ThenTruncatedAndLongLinesClipped()
    {
        var output = string.Concat(Enumerable.Range(1, ProjectSearch.MaxMatches + 5).Select(line => $"a.txt\0{line}\01\0{new string('x', 400)}\n"));

        var result = ProjectSearch.Parse(@"C:\dépôt", output);

        Assert.Equal((ProjectSearch.MaxMatches, true, ProjectSearch.MaxLineChars + 1), (result.Total, result.Truncated, result.Files[0].Matches[0].Text.Length));
    }

    [Fact]
    public void Search_WhenAllWorktrees_ThenEachWorktreeLabelledCurrentFirst()
    {
        var other = Path.Combine(_sandbox.Root, "worktree pagination");
        _sandbox.Git("worktree", "add", "-q", "-b", "feat/pagination", other);
        File.WriteAllText(Path.Combine(other, "src", "dossiers.ts"), "const pageSize = 25\n");

        var current = new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query("pageSize = ") with { MatchCase = true });
        var all = new ProjectSearch(_sandbox.Runner).Search(_sandbox.Work, Query("pageSize = ") with { MatchCase = true, AllWorktrees = true });

        Assert.Equal("src/dossiers.ts:1", Summary(current));
        Assert.Null(current.Files[0].Worktree);
        Assert.Equal("main:src/dossiers.ts:1,feat/pagination:src/dossiers.ts:1", string.Join(',', all.Files.Select(file => $"{file.Worktree}:{file.Relative}:{file.Matches.Count}")));
        Assert.Equal(("const pageSize = 25", Path.Combine(other, "src", "dossiers.ts")), (all.Files[1].Matches[0].Text, all.Files[1].Path));
    }

    public void Dispose() => _sandbox.Dispose();

    private static ProjectSearchQueryModel Query(string pattern) => new(pattern, false, false, false);

    private static string Summary(ProjectSearchModel result) => string.Join(',', result.Files.Select(file => $"{file.Relative}:{file.Matches.Count}"));
}
