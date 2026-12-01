using Tily.Core.Atelier;
using Tily.Core.Settings;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class AtelierFeed
{
    private readonly Action<object> _post;
    private readonly Func<SettingsModel> _settings;
    private readonly BackgroundQueue _queue;
    private readonly ClaudeFolderTrust _trust = new();
    private readonly ClaudeConversations _conversations = new();

    public AtelierFeed(Action<object> post, Func<SettingsModel> settings, Action<Exception> onError)
    {
        _post = post;
        _settings = settings;
        _queue = new BackgroundQueue(onError);
    }

    public void Handle(BridgeCommandModel command)
    {
        switch (command.Type)
        {
            case "atelier.create":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    var mission = MissionFolders.Create(_settings().AtelierRoot(), command.Title, command.Body, KindOf(command.Kind), AutonomyOf(command.Mode), DateTime.Now);
                    return new { type = "atelier.created", request = command.Request, folder = mission.Folder, name = mission.Name, command = mission.Command, prompt = mission.Prompt };
                }));
                break;
            case "atelier.agent":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    var agent = MissionFolders.CreateAgent(command.Path ?? string.Empty, command.Title, command.Name, command.Body, AutonomyOf(command.Mode), DateTime.Now);
                    return new { type = "atelier.agentCreated", request = command.Request, folder = agent.Folder, name = agent.Name, command = agent.Command, prompt = agent.Prompt };
                }));
                break;
            case "atelier.journal":
                _queue.Enqueue(() => MissionFolders.AppendJournal(command.Path ?? string.Empty, DateTime.Now, command.Message ?? string.Empty));
                break;
            case "atelier.root":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    var root = _settings().AtelierRoot();
                    return new { type = "atelier.rooted", request = command.Request, root, trusted = _trust.IsTrusted(root) };
                }));
                break;
            case "atelier.trust":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    var root = _settings().AtelierRoot();
                    Directory.CreateDirectory(root);
                    _trust.Trust(root);
                    return new { type = "atelier.trusted", request = command.Request, root };
                }));
                break;
            case "atelier.resume":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    var chief = command.Kind == "chief";
                    if (chief)
                    {
                        MissionFolders.AppendJournal(command.Path ?? string.Empty, DateTime.Now, "Mission reprise.");
                    }

                    var title = string.IsNullOrWhiteSpace(command.Title) ? Path.GetFileName(command.Path ?? string.Empty) : command.Title.Trim();
                    var session = _conversations.Exists(command.Id) ? command.Id : null;
                    var prompt = !chief ? null : session is null ? MissionFolders.RestartPrompt(title, command.Body ?? string.Empty, command.Path ?? string.Empty) : MissionFolders.ResumePrompt(title);
                    return new { type = "atelier.resumed", request = command.Request, command = MissionFolders.ResumeCommand(AutonomyOf(command.Mode), session), prompt };
                }));
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private void Reply(BridgeCommandModel command, Func<object> run)
    {
        try
        {
            _post(run());
        }
        catch (Exception exception) when (exception is MissionException or IOException or UnauthorizedAccessException)
        {
            _post(new { type = "atelier.failed", request = command.Request, message = UserErrorMessage.Of(exception) });
        }
    }

    private static MissionKind KindOf(string? kind) => kind == "tool" ? MissionKind.Tool : MissionKind.Research;

    private static MissionAutonomy AutonomyOf(string? autonomy) => autonomy switch
    {
        "edits" => MissionAutonomy.Edits,
        "ask" => MissionAutonomy.Ask,
        _ => MissionAutonomy.All
    };
}
