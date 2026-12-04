using System.Text.Json;
using Tily.Core.Forge;
using Tily.Core.Session;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class ForgeFeed
{
    private readonly Action<object> _post;
    private readonly ForgeService _service;
    private readonly Action _gitChanged;
    private readonly Action _created;
    private readonly BackgroundQueue _lists;
    private readonly BackgroundQueue _branches;
    private readonly BackgroundQueue _forms;

    public ForgeFeed(Action<object> post, Func<string> baseBranch, Action gitChanged, Action created, Action<Exception> onError)
    {
        _created = created;
        _post = post;
        _service = new ForgeService(baseBranch: baseBranch);
        _gitChanged = gitChanged;
        _lists = new BackgroundQueue(onError);
        _branches = new BackgroundQueue(onError);
        _forms = new BackgroundQueue(onError);
    }

    public void Handle(BridgeCommandModel command)
    {
        switch (command.Type)
        {
            case "forge.list":
                List(command);
                break;
            case "forge.branch":
                Branch(command);
                break;
            case "forge.form":
                Form(command);
                break;
            case "forge.compare":
                Compare(command);
                break;
            case "forge.create":
                Create(command);
                break;
            case "forge.update":
                Update(command);
                break;
            case "forge.issues":
                Issues(command);
                break;
            case "forge.checks":
                Reply(command, "forge.checks", path => new { checks = _service.Checks(path, command.Number) });
                break;
            case "forge.discussions":
                Reply(command, "forge.discussions", path => new { discussions = _service.Discussions(path, command.Number) });
                break;
            case "forge.reply":
                Reply(command, "forge.replied", path =>
                {
                    _service.ReplyToDiscussion(path, command.Number, command.Id ?? string.Empty, command.Body ?? string.Empty);
                    return new { done = true };
                });
                break;
            case "forge.resolve":
                Reply(command, "forge.resolved", path =>
                {
                    _service.ResolveDiscussion(path, command.Number, command.Id ?? string.Empty);
                    return new { done = true };
                });
                break;
            case "forge.publishReview":
                Reply(command, "forge.reviewPublished", path =>
                {
                    _service.PublishReview(path, command.Number, command.ForgeReview);
                    return new { done = true };
                });
                break;
            case "forge.closeIssue":
                Reply(command, "forge.issueClosed", path =>
                {
                    _service.CloseIssue(path, command.Number);
                    return new { done = true };
                });
                break;
            case "forge.autoMerge":
                Reply(command, "forge.autoMerge", path => new { autoMerge = _service.AutoMerge(path, command.Number) });
                break;
            case "forge.setAutoMerge":
                Reply(command, "forge.autoMergeSet", path => new { autoMerge = _service.SetAutoMerge(path, command.Number, command.Enabled) });
                break;
            case "forge.checkLog":
                Reply(command, "forge.checkLog", path => new { log = _service.CheckLog(path, command.Id, command.Name ?? string.Empty, command.Url ?? string.Empty) });
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private void List(BridgeCommandModel command)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var request = command.Request;
        _lists.Enqueue(() =>
        {
            try
            {
                _post(new { type = "forge.listed", request, path, list = _service.List(path) });
            }
            catch (Exception exception)
            {
                _post(new { type = "forge.listed", request, path, error = UserErrorMessage.Of(exception) });
            }
        });
    }

    private void Reply(BridgeCommandModel command, string type, Func<string, object> read)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var request = command.Request;
        _lists.Enqueue(() =>
        {
            try
            {
                var payload = JsonSerializer.SerializeToNode(read(path), SessionRepository.JsonOptions)!.AsObject();
                payload["type"] = type;
                payload["request"] = request;
                _post(payload);
            }
            catch (Exception exception)
            {
                _post(new { type, request, error = UserErrorMessage.Of(exception) });
            }
        });
    }

    private void Issues(BridgeCommandModel command)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var request = command.Request;
        var mine = command.Enabled;
        var search = command.Body;
        _lists.Enqueue(() =>
        {
            try
            {
                _post(new { type = "forge.issues", request, list = _service.Issues(path, mine, search) });
            }
            catch (Exception exception)
            {
                _post(new { type = "forge.issues", request, error = UserErrorMessage.Of(exception) });
            }
        });
    }

    private void Branch(BridgeCommandModel command)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var branch = command.Branch ?? throw new InvalidOperationException("Branche manquante.");
        var force = command.Force;
        var merged = command.Merged;
        _branches.Enqueue(() =>
        {
            BranchMergeRequestsModel result;
            try
            {
                result = _service.ForBranch(path, branch, force, merged);
            }
            catch (Exception exception)
            {
                result = new BranchMergeRequestsModel(null, [], UserErrorMessage.Of(exception));
            }

            _post(new { type = "forge.branchListed", path, branch, merged, result });
        });
    }

    private void Form(BridgeCommandModel command)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var request = command.Request;
        var source = command.Branch;
        var target = command.Target;
        var number = NumberOf(command);
        _forms.Enqueue(() =>
        {
            try
            {
                _post(new { type = "forge.formLoaded", request, path, form = _service.FormData(path, source, number, target) });
            }
            catch (Exception exception)
            {
                _post(new { type = "forge.formLoaded", request, path, error = UserErrorMessage.Of(exception) });
            }
        });
    }

    private void Compare(BridgeCommandModel command)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var source = command.Branch ?? throw new InvalidOperationException("Branche manquante.");
        var target = command.Target ?? string.Empty;
        var request = command.Request;
        var number = NumberOf(command);
        _forms.Enqueue(() =>
        {
            try
            {
                _post(new { type = "forge.compared", request, path, branch = _service.BranchInfo(path, source, target, number) });
            }
            catch (Exception exception)
            {
                _post(new { type = "forge.compared", request, path, error = UserErrorMessage.Of(exception) });
            }
        });
    }

    private void Create(BridgeCommandModel command)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var request = command.Request;
        var input = command.MergeRequest;
        var push = command.Push;
        _forms.Enqueue(() =>
        {
            try
            {
                var created = _service.Create(path, input, push);
                _post(new { type = "forge.created", request, path, source = input?.SourceBranch, created });
                _created();
            }
            catch (Exception exception)
            {
                _post(new { type = "forge.created", request, path, source = input?.SourceBranch, error = UserErrorMessage.Of(exception) });
            }
            finally
            {
                if (push)
                {
                    _gitChanged();
                }
            }
        });
    }

    private void Update(BridgeCommandModel command)
    {
        var path = command.Path ?? throw new InvalidOperationException("Chemin manquant.");
        var request = command.Request;
        var number = command.Number;
        var original = command.Original;
        var input = command.MergeRequest;
        var push = command.Push;
        var close = command.Close;
        _forms.Enqueue(() =>
        {
            try
            {
                var updated = _service.Update(path, number, original, input, push, close);
                _post(new { type = "forge.updated", request, path, source = input?.SourceBranch, updated });
            }
            catch (Exception exception)
            {
                _post(new { type = "forge.updated", request, path, source = input?.SourceBranch, error = UserErrorMessage.Of(exception) });
            }
            finally
            {
                if (push)
                {
                    _gitChanged();
                }
            }
        });
    }

    private static int? NumberOf(BridgeCommandModel command) => command.Number > 0 ? command.Number : null;
}
