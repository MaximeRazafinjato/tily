using Tily.Core.Git;
using Tily.Core.StatusLog;
using Tily.Core.Turns;

namespace Tily.Host.Bridge;

public sealed class TurnsFeed
{
    private readonly Action<object> _post;
    private readonly TurnRecorder _turns;
    private readonly BackgroundQueue _queue;

    public TurnsFeed(Action<object> post, string dataDirectory, Action<Exception> onError)
    {
        _post = post;
        _turns = new TurnRecorder(new GitRunner(), dataDirectory);
        _queue = new BackgroundQueue(onError);
    }

    public void Handle(BridgeCommandModel command)
    {
        var folder = command.Path ?? string.Empty;
        switch (command.Type)
        {
            case "turns.begin":
                _queue.Enqueue(() => Quietly(() => _turns.Begin(folder, command.Pane ?? string.Empty, DateTime.UtcNow), folder));
                break;
            case "turns.end":
                _queue.Enqueue(() => Quietly(() => _turns.End(folder, command.Pane ?? string.Empty, command.Body, DateTime.UtcNow), folder));
                break;
            case "turns.list":
                _queue.Enqueue(() => Reply(command, () => _turns.List(folder)));
                break;
            case "turns.undo":
                _queue.Enqueue(() => Reply(command, () => _turns.Undo(folder, command.Id ?? string.Empty)));
                break;
            case "turns.redo":
                _queue.Enqueue(() => Reply(command, () => _turns.Redo(folder, command.Id ?? string.Empty)));
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private void Quietly(Func<AgentTurnModel?> record, string folder)
    {
        try
        {
            if (record() is not null)
            {
                _post(new { type = "turns.changed", path = folder });
            }
        }
        catch (Exception exception) when (exception is GitCommandException or IOException or UnauthorizedAccessException)
        {
        }
    }

    private void Reply(BridgeCommandModel command, Func<object> run)
    {
        try
        {
            run();
            _post(new { type = "turns.listed", request = command.Request, turns = _turns.List(command.Path ?? string.Empty) });
        }
        catch (Exception exception) when (exception is TurnException or GitCommandException or IOException or UnauthorizedAccessException)
        {
            _post(new { type = "turns.failed", request = command.Request, message = UserErrorMessage.Of(exception) });
        }
    }
}
