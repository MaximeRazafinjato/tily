using Tily.Core.Tests.Git;
using Tily.Core.Turns;
using Xunit;

namespace Tily.Core.Tests.Turns;

public sealed class TurnRecorderTests : IDisposable
{
    private static readonly DateTime Start = new(2026, 12, 1, 14, 0, 0, DateTimeKind.Utc);

    private readonly GitSandbox _git = new();
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-tours-" + Guid.NewGuid().ToString("N"));
    private readonly TurnRecorder _turns;

    public TurnRecorderTests()
    {
        _turns = new TurnRecorder(_git.Runner, _data);
        _git.Commit("init", ("app.ts", "un\ndeux\n"), ("vieux.ts", "à supprimer\n"));
    }

    private AgentTurnModel RecordTurn()
    {
        _turns.Begin(_git.Work, "pane-a", Start);
        _git.Write("app.ts", "un\ndeux modifié\ntrois\n");
        _git.Write("nouveau.ts", "créé par Claude\n");
        File.Delete(Path.Combine(_git.Work, "vieux.ts"));
        return _turns.End(_git.Work, "pane-a", "Pagination en place.", Start.AddMinutes(4))!;
    }

    [Fact]
    public void End_WhenFilesChanged_ThenTurnListsThemWithCounts()
    {
        var turn = RecordTurn();

        var files = string.Join(",", turn.Files.OrderBy(file => file.Path).Select(file => $"{file.Path}:{file.Status}:+{file.Added}-{file.Removed}"));
        Assert.Equal((1, "Pagination en place.", "app.ts:M:+2-1,nouveau.ts:A:+1-0,vieux.ts:D:+0-1"), (turn.Number, turn.Summary, files));
    }

    [Fact]
    public void Undo_WhenTurnEnded_ThenFilesBackToBeforeAndRedoRestoresThem()
    {
        var turn = RecordTurn();

        _turns.Undo(_git.Work, turn.Id);
        var undone = (_git.Read("app.ts"), _git.Exists("nouveau.ts"), _git.Exists("vieux.ts"));
        _turns.Redo(_git.Work, turn.Id);
        var redone = (_git.Read("app.ts"), _git.Exists("nouveau.ts"), _git.Exists("vieux.ts"));

        Assert.Equal((("un\ndeux\n", false, true), ("un\ndeux modifié\ntrois\n", true, false)), (undone, redone));
    }

    [Fact]
    public void Undo_WhenTurnUndone_ThenUntouchedFilesKeepTheirChanges()
    {
        _git.Write("autre.ts", "modifié par vous\n");
        var turn = RecordTurn();

        _turns.Undo(_git.Work, turn.Id);

        Assert.Equal(("modifié par vous\n", true), (_git.Read("autre.ts"), _turns.List(_git.Work).Single().Undone));
    }

    [Fact]
    public void Undo_WhenTwice_ThenRefusedInFrench()
    {
        var turn = RecordTurn();
        _turns.Undo(_git.Work, turn.Id);

        var exception = Assert.Throws<TurnException>(() => _turns.Undo(_git.Work, turn.Id));

        Assert.Contains("déjà annulé", exception.Message);
    }

    [Fact]
    public void Begin_WhenTurnStillOpen_ThenReplacedAndNumberedAfterLastTurn()
    {
        RecordTurn();
        _turns.Begin(_git.Work, "pane-a", Start.AddMinutes(10));
        var second = _turns.Begin(_git.Work, "pane-a", Start.AddMinutes(11));

        Assert.Equal((2, 2), (_turns.List(_git.Work).Count, second.Number));
    }

    public void Dispose()
    {
        _git.Dispose();
        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, true);
        }
    }
}
