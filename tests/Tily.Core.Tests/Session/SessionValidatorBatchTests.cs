using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class SessionValidatorBatchTests
{
    [Fact]
    public void Validate_WhenBatchTaskDependsOnLaterOrUnknownTask_ThenOnlyEarlierDependenciesKept()
    {
        var session = SessionFactory.Initial();
        session.Batches = [new BatchModel
        {
            Id = "l1",
            Title = "Espace superviseur",
            Need = "Les superviseurs filtrent les dossiers.",
            Repository = @"D:\dépôts\client",
            Tasks =
            [
                new BatchTaskModel { Id = "a", Title = "Rôle", Brief = "Ajouter le rôle.", After = ["b"] },
                new BatchTaskModel { Id = "b", Title = "Filtre", Brief = "Filtrer.", After = ["a", "a", "inconnue"], Zones = ["dossiers", new string('z', 80)] }
            ]
        }];

        var result = SessionValidator.Validate(session);

        var tasks = session.Batches.Single().Tasks;
        Assert.Equal((true, "", "a", "dossiers"), (result.IsValid, string.Join(",", tasks[0].After), string.Join(",", tasks[1].After), string.Join(",", tasks[1].Zones)));
    }

    [Fact]
    public void Validate_WhenBatchWithoutRepository_ThenDropped()
    {
        var session = SessionFactory.Initial();
        session.Batches = [new BatchModel { Id = "l1", Title = "Sans dépôt", Need = "x", Repository = "" }];

        SessionValidator.Validate(session);

        Assert.Empty(session.Batches);
    }
    [Fact]
    public void Validate_WhenTrialResultsInvalid_ThenFilteredAndClipped()
    {
        var session = SessionFactory.Initial();
        session.Batches = [new BatchModel
        {
            Id = "l1",
            Title = "Espace superviseur",
            Need = "x",
            Repository = @"D:\dépôts\client",
            Trial = new BatchTrialStateModel
            {
                Path = @"D:\worktrees\client-essai",
                Branch = "feat/essai",
                Base = "develop",
                Results =
                [
                    new BatchTrialResultModel { Branch = "feat/role", Outcome = "conflict", Files = Enumerable.Range(0, 30).Select(index => $"f{index}.cs").ToList() },
                    new BatchTrialResultModel { Branch = "feat/docs", Outcome = "inventé" },
                    new BatchTrialResultModel { Branch = "feat/filtre", Outcome = "failed", Message = new string('m', 400) }
                ]
            }
        }];

        SessionValidator.Validate(session);

        var results = session.Batches.Single().Trial!.Results;
        Assert.Equal(("feat/role,feat/filtre", 20, 300), (string.Join(",", results.Select(result => result.Branch)), results[0].Files.Count, results[1].Message!.Length));
    }

    [Fact]
    public void Validate_WhenTrialWithoutPath_ThenTrialDropped()
    {
        var session = SessionFactory.Initial();
        session.Batches = [new BatchModel { Id = "l1", Title = "Lot", Need = "x", Repository = @"D:\dépôts\client", Trial = new BatchTrialStateModel { Branch = "feat/essai", Base = "develop" } }];

        SessionValidator.Validate(session);

        Assert.Null(session.Batches.Single().Trial);
    }
}
