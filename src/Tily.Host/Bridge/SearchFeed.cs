using Tily.Core.Files;
using Tily.Core.Git;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class SearchFeed
{
    private readonly Action<object> _post;
    private readonly ProjectSearch _search = new(new GitRunner());
    private readonly BackgroundQueue _queue;
    private int _latest;

    public SearchFeed(Action<object> post, Action<Exception> onError)
    {
        _post = post;
        _queue = new BackgroundQueue(onError);
    }

    public void Handle(BridgeCommandModel command)
    {
        switch (command.Type)
        {
            case "search.run":
                Interlocked.Exchange(ref _latest, command.Request);
                _queue.Enqueue(() => Run(command));
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private void Run(BridgeCommandModel command)
    {
        if (Volatile.Read(ref _latest) != command.Request)
        {
            return;
        }

        try
        {
            var query = new ProjectSearchQueryModel(command.Pattern ?? string.Empty, command.MatchCase, command.WholeWord, command.Regex, command.AllWorktrees);
            var result = _search.Search(command.Path ?? string.Empty, query);
            _post(new { type = "search.results", request = command.Request, root = result.Root, files = result.Files, total = result.Total, truncated = result.Truncated });
        }
        catch (Exception exception) when (exception is ProjectSearchException or GitCommandException or IOException or UnauthorizedAccessException)
        {
            _post(new { type = "search.failed", request = command.Request, message = UserErrorMessage.Of(exception) });
        }
    }
}
