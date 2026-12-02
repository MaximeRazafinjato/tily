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
}
