using System.Text.Json;
using Tily.Core.Git;
using Tily.Core.Review;
using Tily.Core.Session;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class ReviewFeed
{
    private readonly Action<object> _post;
    private readonly ReviewService _reviews;
    private readonly BackgroundQueue _summaries;
    private readonly BackgroundQueue _diffs;

    public ReviewFeed(Action<object> post, Func<string> defaultBase, string dataDirectory, Action<Exception> onError)
    {
        _post = post;
        _reviews = new ReviewService(new GitRunner(), new ReviewStateRepository(dataDirectory), defaultBase);
        _summaries = new BackgroundQueue(onError);
        _diffs = new BackgroundQueue(onError);
    }

    public void Handle(BridgeCommandModel command)
    {
        switch (command.Type)
        {
            case "review.open":
                _summaries.Enqueue(() => Reply(command, "review.summary", () => new { summary = _reviews.Open(Required(command.Path), ScopeOf(command.Scope), TurnOf(command), command.ReviewTarget) }));
                break;
            case "review.diff":
                _diffs.Enqueue(() => Reply(command, "review.diffLoaded", () => new { diff = _reviews.Diff(Required(command.Path), Required(command.Commit), Required(command.Reference), Required(command.File), command.OldFile) }));
                break;
            case "review.seen":
                _summaries.Enqueue(() => Reply(command, "review.summary", () => new { summary = _reviews.MarkSeen(Required(command.Path), Required(command.File), command.Enabled) }));
                break;
            case "review.comment":
                _summaries.Enqueue(() => Reply(command, "review.summary", () => new
                {
                    summary = string.IsNullOrEmpty(command.Id)
                        ? _reviews.AddComment(Required(command.Path), Required(command.File), command.Line, command.EndLine, command.Body)
                        : _reviews.EditComment(Required(command.Path), command.Id, command.Body)
                }));
                break;
            case "review.uncomment":
                _summaries.Enqueue(() => Reply(command, "review.summary", () => new { summary = _reviews.DeleteComment(Required(command.Path), Required(command.Id)) }));
                break;
            case "review.resolve":
                _summaries.Enqueue(() => Reply(command, "review.summary", () => new { summary = _reviews.ResolveComment(Required(command.Path), Required(command.Id), command.Enabled) }));
                break;
            case "review.resend":
                _summaries.Enqueue(() => Reply(command, "review.summary", () => new { summary = _reviews.ResendComment(Required(command.Path), Required(command.Id)) }));
                break;
            case "review.status":
                _summaries.Enqueue(() => Reply(command, "review.status", () => new { status = _reviews.Status(Required(command.Path)) }));
                break;
            case "review.reviewer":
                _summaries.Enqueue(() => Reply(command, "review.reviewer", () => _reviews.Reviewer(Required(command.Path))));
                break;
            case "review.compose":
                _summaries.Enqueue(() => Reply(command, "review.composed", () => new { message = _reviews.Compose(Required(command.Path)) }));
                break;
            case "review.publication":
                _summaries.Enqueue(() => Reply(command, "review.publication", () => new { publication = _reviews.Publication(Required(command.Path)) }));
                break;
            case "review.sent":
                _summaries.Enqueue(() => Reply(command, "review.summary", () => new { summary = _reviews.MarkSent(Required(command.Path), command.Ids ?? [], Required(command.Reference)) }));
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private void Reply(BridgeCommandModel command, string type, Func<object> read)
    {
        try
        {
            var payload = JsonSerializer.SerializeToNode(read(), SessionRepository.JsonOptions)!.AsObject();
            payload["type"] = type;
            payload["request"] = command.Request;
            _post(payload);
        }
        catch (Exception exception)
        {
            _post(new { type = "review.failed", request = command.Request, message = UserErrorMessage.Of(exception), output = (exception as GitCommandException)?.Output is { Length: > 0 } output ? output : null });
        }
    }

    private static string Required(string? value) => string.IsNullOrWhiteSpace(value) ? throw new GitCommandException("Requête de revue incomplète.", string.Empty) : value;

    private static ReviewTurnRangeModel? TurnOf(BridgeCommandModel command) =>
        command.Scope == "turn" && command.Commit is { } from && command.Reference is { } to ? new ReviewTurnRangeModel(from, to, command.Title ?? "le tour") : null;

    private static ReviewScope ScopeOf(string? scope) => scope switch
    {
        "turn" => ReviewScope.Turn,
        "sinceReview" => ReviewScope.SinceReview,
        "uncommitted" => ReviewScope.Uncommitted,
        "mergeRequest" => ReviewScope.MergeRequest,
        _ => ReviewScope.Branch
    };
}
