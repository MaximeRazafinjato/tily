using Tily.Core.Git;
using Xunit;

namespace Tily.Core.Tests.Git;

public sealed class GitLineHistoryTests : IDisposable
{
    private readonly GitSandbox _sandbox = new();

    [Fact]
    public void Of_WhenLineChangedTwice_ThenCommitsNewestFirstWithReferencesAndBranches()
    {
        _sandbox.Commit("Charger tous les dossiers (!41)", ("src/useDossiers.ts", "un\nconst pageSize = 1000\ntrois\n"));
        _sandbox.Commit("Ajouter un fichier sans rapport", ("autre.txt", "x\n"));
        _sandbox.Git("checkout", "-q", "-b", "feat/pagination");
        _sandbox.Commit("Paginer l’API des dossiers (#147)", ("src/useDossiers.ts", "zéro\nun\nconst pageSize = 50\ntrois\n"));

        var history = new GitLineHistory(_sandbox.Runner).Of(Path.Combine(_sandbox.Work, "src", "useDossiers.ts"), 3);

        Assert.Equal(("src/useDossiers.ts", "const pageSize = 50", false), (history.Relative, history.Text, history.Uncommitted));
        Assert.Equal("Paginer l’API des dossiers (#147)|Charger tous les dossiers (!41)", string.Join('|', history.Commits.Select(commit => commit.Subject)));
        Assert.Equal(("#147", "!41"), (history.Commits[0].Reference, history.Commits[1].Reference));
        Assert.Equal(("feat/pagination", "feat/pagination,main"), (string.Join(',', history.Commits[0].Branches), string.Join(',', history.Commits[1].Branches.Order())));
        Assert.Equal(("Tily Tests", 7), (history.Commits[0].Author, history.Commits[0].Short.Length));
    }

    [Fact]
    public void Of_WhenLineModifiedInWorkingTree_ThenUncommitted()
    {
        _sandbox.Commit("base", ("a.txt", "un\ndeux\n"));
        _sandbox.Write("a.txt", "un\ndeux modifiée\n");

        var history = new GitLineHistory(_sandbox.Runner).Of(Path.Combine(_sandbox.Work, "a.txt"), 2);

        Assert.Equal((true, "deux modifiée", 0), (history.Uncommitted, history.Text, history.Commits.Count));
    }

    [Fact]
    public void Of_WhenLinesInsertedAbove_ThenFollowsOriginalLine()
    {
        _sandbox.Commit("première", ("a.txt", "cible\n"));
        _sandbox.Commit("ajout au-dessus", ("a.txt", "nouvelle\nautre\ncible\n"));

        var history = new GitLineHistory(_sandbox.Runner).Of(Path.Combine(_sandbox.Work, "a.txt"), 3);

        Assert.Equal("première", string.Join('|', history.Commits.Select(commit => commit.Subject)));
    }

    [Fact]
    public void Of_WhenUntrackedFileOrMissingLine_ThenFrenchErrors()
    {
        _sandbox.Commit("base", ("a.txt", "un\n"));
        _sandbox.Write("nouveau.txt", "x\n");
        var history = new GitLineHistory(_sandbox.Runner);

        Assert.Contains("n’est pas suivi par Git", Assert.Throws<GitCommandException>(() => history.Of(Path.Combine(_sandbox.Work, "nouveau.txt"), 1)).Message);
        Assert.Equal("La ligne 5 n’existe pas dans a.txt.", Assert.Throws<GitCommandException>(() => history.Of(Path.Combine(_sandbox.Work, "a.txt"), 5)).Message);
    }

    [Fact]
    public void Of_WhenRevision_ThenLineReadInThatRevisionEvenIfFileDeleted()
    {
        var first = _sandbox.Commit("création", ("a.txt", "un\ndeux\n"));
        _sandbox.Commit("deux corrigé", ("a.txt", "un\nDEUX\n"));
        File.Delete(Path.Combine(_sandbox.Work, "a.txt"));
        var history = new GitLineHistory(_sandbox.Runner);

        var atFirst = history.Of(Path.Combine(_sandbox.Work, "a.txt"), 2, first);
        var atHead = history.Of(Path.Combine(_sandbox.Work, "a.txt"), 2, "HEAD");

        Assert.Equal(("deux", "création"), (atFirst.Text, string.Join('|', atFirst.Commits.Select(commit => commit.Subject))));
        Assert.Equal(("DEUX", "deux corrigé|création"), (atHead.Text, string.Join('|', atHead.Commits.Select(commit => commit.Subject))));
        Assert.Equal("b.txt n’existe pas dans " + GitRepository.Short(first) + ".", Assert.Throws<GitCommandException>(() => history.Of(Path.Combine(_sandbox.Work, "b.txt"), 1, first)).Message);
        Assert.Equal("Révision invalide.", Assert.Throws<GitCommandException>(() => history.Of(Path.Combine(_sandbox.Work, "a.txt"), 1, "--output=x")).Message);
    }

    [Theory]
    [InlineData("Merge pull request #264 from moi/branche", "#264")]
    [InlineData("✨ Rechercher dans le projet (#266)", "#266")]
    [InlineData("Corriger la pagination !41", "!41")]
    [InlineData("Version 2#3 sans référence", null)]
    public void ReferenceOf_WhenSubject_ThenLastMergeRequestReference(string subject, string? expected)
    {
        Assert.Equal(expected, GitLineHistory.ReferenceOf(subject));
    }

    public void Dispose() => _sandbox.Dispose();
}
