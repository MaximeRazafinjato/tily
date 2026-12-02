using Tily.Core.Git;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class LineHistoryFeed
{
    private readonly Action<object> _post;
    private readonly GitLineHistory _history = new(new GitRunner());
    private readonly BackgroundQueue _queue;

    public LineHistoryFeed(Action<object> post, Action<Exception> onError)
    {
        _post = post;
        _queue = new BackgroundQueue(onError);
    }

    public void Handle(BridgeCommandModel command)
    {
        switch (command.Type)
        {
            case "lines.history":
                _queue.Enqueue(() => Run(command));
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private void Run(BridgeCommandModel command)
    {
        try
        {
            _post(new { type = "lines.read", request = command.Request, history = _history.Of(command.Path ?? string.Empty, command.Line, string.IsNullOrEmpty(command.Commit) ? null : command.Commit) });
        }
        catch (Exception exception) when (exception is GitCommandException or IOException or UnauthorizedAccessException)
        {
            _post(new { type = "lines.failed", request = command.Request, message = UserErrorMessage.Of(exception) });
        }
    }
}
