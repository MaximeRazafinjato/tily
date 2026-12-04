using Tily.Core.Atelier;
using Tily.Core.Git;
using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class AtelierFeed
{
    private readonly Action<object> _post;
    private readonly string _dataDirectory;
    private readonly Func<SettingsModel> _settings;
    private readonly BackgroundQueue _queue;
    private readonly ClaudeFolderTrust _trust = new();
    private readonly ClaudeBypassPrompt _bypassPrompt = new();
    private readonly ClaudeConversations _conversations = new();
    private readonly BatchTrial _trial = new(new GitRunner());
    private readonly Dictionary<string, DateTime?> _fired = new();

    public AtelierFeed(Action<object> post, Func<SettingsModel> settings, string dataDirectory, Action<Exception> onError)
    {
        _post = post;
        _dataDirectory = dataDirectory;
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
            case "atelier.plan":
                _queue.Enqueue(() => Reply(command, () => new { type = "atelier.plan", request = command.Request, steps = TaskPlan.ApprovedSteps(TaskPlan.TranscriptOf(_dataDirectory, command.Pane)) }));
                break;
            case "atelier.trial":
                _queue.Enqueue(() => Reply(command, () => new { type = "atelier.trialRan", request = command.Request, trial = _trial.Run(command.Path ?? string.Empty, command.Branch ?? string.Empty, command.Base ?? string.Empty, command.Branches ?? []) }));
                break;
            case "atelier.templates":
                _queue.Enqueue(() => Reply(command, () => new { type = "atelier.templates", request = command.Request, templates = TaskTemplates.For(command.Path) }));
                break;
            case "atelier.root":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    var root = _settings().AtelierRoot();
                    return new { type = "atelier.rooted", request = command.Request, root, trusted = _trust.IsTrusted(root) };
                }));
                break;
            case "atelier.bypassPrompt":
                _queue.Enqueue(() => Reply(command, () => new { type = "atelier.bypassPrompt", request = command.Request, skipped = _bypassPrompt.IsSkipped() }));
                break;
            case "atelier.skipBypassPrompt":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    _bypassPrompt.Skip();
                    return new { type = "atelier.bypassPromptSkipped", request = command.Request, skipped = true };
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
            case "atelier.rerun":
                _queue.Enqueue(() => Reply(command, () =>
                {
                    var now = DateTime.Now;
                    var folder = command.Path ?? string.Empty;
                    MissionFolders.AppendJournal(folder, now, command.Kind == "scheduled" ? "Exécution planifiée lancée." : "Nouvelle exécution lancée.");
                    var title = string.IsNullOrWhiteSpace(command.Title) ? Path.GetFileName(folder) : command.Title.Trim();
                    return new { type = "atelier.reran", request = command.Request, command = MissionFolders.CommandFor(AutonomyOf(command.Mode)), prompt = MissionFolders.RunPrompt(title, command.Body ?? string.Empty, folder, KindOf(command.Scope), now) };
                }));
                break;
            case "atelier.claudeResume":
                _queue.Enqueue(() => Reply(command, () => _conversations.Exists(command.Id)
                    ? new { type = "atelier.claudeResumed", request = command.Request, command = ClaudeConversations.ResumeCommand(command.Id!) }
                    : throw new MissionException("Cette conversation de Claude Code n’existe plus : relancez claude.")));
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
                    var prompt = !chief ? null : session is null ? MissionFolders.RestartPrompt(title, command.Body ?? string.Empty, command.Path ?? string.Empty, KindOf(command.Scope)) : MissionFolders.ResumePrompt(title);
                    return new { type = "atelier.resumed", request = command.Request, command = MissionFolders.ResumeCommand(AutonomyOf(command.Mode), session), prompt, session };
                }));
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    public void CheckSchedules(SessionModel? session, DateTime nowUtc)
    {
        if (session is null)
        {
            return;
        }

        foreach (var missionId in MissionSchedule.Due(session, nowUtc))
        {
            var lastRun = session.Workspaces.First(workspace => workspace.Mission?.Id == missionId).Mission!.LastRunUtc;
            if (_fired.TryGetValue(missionId, out var fired) && fired == lastRun)
            {
                continue;
            }

            _fired[missionId] = lastRun;
            _post(new { type = "atelier.due", mission = missionId });
        }
    }

    private void Reply(BridgeCommandModel command, Func<object> run)
    {
        try
        {
            _post(run());
        }
        catch (Exception exception) when (exception is MissionException or BatchTrialException or GitCommandException or IOException or UnauthorizedAccessException)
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
