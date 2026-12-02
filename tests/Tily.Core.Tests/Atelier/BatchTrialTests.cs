using Tily.Core.Atelier;
using Tily.Core.Tests.Git;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class BatchTrialTests : IDisposable
{
    private const string TrialBranch = "lot-superviseurs-essai";

    private readonly GitSandbox _sandbox = new();
    private readonly string _trial;

    public BatchTrialTests()
    {
        _sandbox.Commit("base", ("users.txt", "base\n"), ("app.txt", "un\n"));
        _sandbox.Git("branch", "feat/ancienne");
        Branch("feat/role", ("users.txt", "rôle\n"));
        Branch("feat/filtre", ("users.txt", "filtre\n"));
        Branch("feat/docs", ("docs.md", "# Guide\n"));
        _trial = Path.Combine(_sandbox.Root, "essai du lot");
        _sandbox.Git("worktree", "add", "-q", "-b", TrialBranch, _trial, "main");
    }

    [Fact]
    public void Run_WhenBranchesMergeCleanly_ThenMergedInTrial()
    {
        var trial = new BatchTrial(_sandbox.Runner).Run(_trial, TrialBranch, "main", ["feat/role", "feat/docs"]);

        Assert.Equal("merged,merged", Outcomes(trial));
        Assert.Equal(("rôle\n", true), (File.ReadAllText(Path.Combine(_trial, "users.txt")), File.Exists(Path.Combine(_trial, "docs.md"))));
        Assert.Equal(_sandbox.GitIn(_trial, "rev-parse", "HEAD").Trim(), trial.Head);
    }

    [Fact]
    public void Run_WhenConflict_ThenFilesReportedAndOtherBranchesMerged()
    {
        var trial = new BatchTrial(_sandbox.Runner).Run(_trial, TrialBranch, "main", ["feat/role", "feat/filtre", "feat/docs"]);

        Assert.Equal("merged,conflict,merged", Outcomes(trial));
        Assert.Equal("users.txt", string.Join(',', trial.Branches[1].Files));
        Assert.Equal(string.Empty, _sandbox.GitIn(_trial, "status", "--porcelain").Trim());
        Assert.Equal("rôle\n", File.ReadAllText(Path.Combine(_trial, "users.txt")));
    }

    [Fact]
    public void Run_WhenBranchInBaseOrMissing_ThenIncludedOrMissing()
    {
        var trial = new BatchTrial(_sandbox.Runner).Run(_trial, TrialBranch, "main", ["feat/ancienne", "feat/inconnue", "--orphan"]);

        Assert.Equal("included,missing,missing", Outcomes(trial));
    }

    [Fact]
    public void Run_WhenRunAgain_ThenRestartsFromBase()
    {
        var trial = new BatchTrial(_sandbox.Runner);
        trial.Run(_trial, TrialBranch, "main", ["feat/role"]);

        trial.Run(_trial, TrialBranch, "main", ["feat/docs"]);

        Assert.Equal(("base\n", true), (File.ReadAllText(Path.Combine(_trial, "users.txt")), File.Exists(Path.Combine(_trial, "docs.md"))));
    }

    [Fact]
    public void Run_WhenMainWorkingCopy_ThenRefusedAndUntouched()
    {
        var head = _sandbox.Head();

        var error = Assert.Throws<BatchTrialException>(() => new BatchTrial(_sandbox.Runner).Run(_sandbox.Work, "main", "feat/role", ["feat/docs"]));

        Assert.Contains("pas le worktree d’essai", error.Message);
        Assert.Equal(head, _sandbox.Head());
    }

    [Fact]
    public void Run_WhenOtherBranchCheckedOut_ThenRefused()
    {
        Assert.Throws<BatchTrialException>(() => new BatchTrial(_sandbox.Runner).Run(_trial, "autre-branche", "main", ["feat/docs"]));
    }

    [Fact]
    public void Run_WhenTrackedChanges_ThenRefusedAndChangesKept()
    {
        File.WriteAllText(Path.Combine(_trial, "app.txt"), "modifié\n");

        var error = Assert.Throws<BatchTrialException>(() => new BatchTrial(_sandbox.Runner).Run(_trial, TrialBranch, "main", ["feat/docs"]));

        Assert.Contains("modifications suivies", error.Message);
        Assert.Equal("modifié\n", File.ReadAllText(Path.Combine(_trial, "app.txt")));
    }

    [Fact]
    public void Run_WhenUnknownBase_ThenRefused()
    {
        var error = Assert.Throws<BatchTrialException>(() => new BatchTrial(_sandbox.Runner).Run(_trial, TrialBranch, "develop", ["feat/docs"]));

        Assert.Contains("« develop » est introuvable", error.Message);
    }

    [Fact]
    public void Run_WhenNoBranch_ThenRefused()
    {
        Assert.Throws<BatchTrialException>(() => new BatchTrial(_sandbox.Runner).Run(_trial, TrialBranch, "main", []));
    }

    public void Dispose() => _sandbox.Dispose();

    private static string Outcomes(BatchTrialModel trial) => string.Join(',', trial.Branches.Select(branch => branch.Outcome.ToString().ToLowerInvariant()));

    private void Branch(string name, params (string Path, string Content)[] files)
    {
        _sandbox.Git("checkout", "-q", "-b", name, "main");
        _sandbox.Commit(name, files);
        _sandbox.Git("checkout", "-q", "main");
    }
}
