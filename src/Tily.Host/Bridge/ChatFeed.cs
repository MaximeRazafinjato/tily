using System.Text.Json.Nodes;
using Tily.Core.Agents;
using Tily.Core.ClaudeStream;
using Tily.Core.Mcp;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class ChatFeed : IDisposable
{
    private readonly Action<object> _broadcast;
    private readonly AgentStateRepository _states;
    private readonly ClaudeChats _chats;

    public ChatFeed(string dataDirectory, Action<object> broadcast)
    {
        _broadcast = broadcast;
        _states = new AgentStateRepository(dataDirectory);
        _chats = new ClaudeChats(OnEvent, OnExit);
    }

    public IReadOnlyList<PaneProbeModel> Probes() => _chats.Probes();

    public void Handle(BridgeCommandModel command, Action<object> post)
    {
        var pane = command.Pane ?? string.Empty;
        try
        {
            switch (command.Type)
            {
                case "chat.start":
                    _chats.Start(new ChatStartModel(pane, command.Path ?? string.Empty, command.Mode ?? "default", command.Id, ClaudeCli.McpConfig, command.Body));
                    Report(pane, "working", "Claude démarre…", null);
                    break;
                case "chat.send":
                    _chats.Write(pane, ClaudeStreamInput.UserMessage(command.Body ?? string.Empty));
                    Report(pane, "working", "Message envoyé", null);
                    break;
                case "chat.allow":
                    _chats.Write(pane, ClaudeStreamInput.Allow(command.Id ?? string.Empty, ParseData(command.Data)));
                    Report(pane, "working", "Autorisé", null);
                    break;
                case "chat.deny":
                    _chats.Write(pane, ClaudeStreamInput.Deny(command.Id ?? string.Empty, command.Body ?? string.Empty));
                    Report(pane, "working", "Refusé", null);
                    break;
                case "chat.answer":
                    _chats.Write(pane, AnswerLine(command));
                    Report(pane, "working", "Réponse envoyée", null);
                    break;
                case "chat.interrupt":
                    _chats.Write(pane, ClaudeStreamInput.Interrupt($"interruption-{Guid.NewGuid():N}"));
                    break;
                case "chat.stop":
                    _chats.Stop(pane);
                    break;
                default:
                    throw new InvalidOperationException($"Commande inconnue : {command.Type}");
            }
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or ArgumentException)
        {
            post(new { type = "chat.failed", pane, message = UserErrorMessage.Of(exception) });
        }
    }

    public void Dispose() => _chats.Dispose();

    private static JsonNode? ParseData(string? data) => string.IsNullOrWhiteSpace(data) ? null : JsonNode.Parse(data);

    private static string AnswerLine(BridgeCommandModel command)
    {
        var data = ParseData(command.Data) as JsonObject ?? throw new InvalidOperationException("Réponse vide.");
        var answers = (data["answers"] as JsonObject ?? []).ToDictionary(pair => pair.Key, pair => pair.Value?.GetValue<string>() ?? string.Empty);
        return ClaudeStreamInput.Answer(command.Id ?? string.Empty, data["input"], answers);
    }

    private void OnEvent(string pane, ChatEventModel chatEvent)
    {
        switch (chatEvent.Kind)
        {
            case ChatEventKind.Permission:
                Report(pane, "waiting", $"Autorisation : {chatEvent.ToolName}", chatEvent.Summary);
                break;
            case ChatEventKind.Question:
                Report(pane, "waiting", "Claude pose une question", null);
                break;
            case ChatEventKind.Plan:
                Report(pane, "waiting", "Plan à valider", null);
                break;
            case ChatEventKind.Finished:
                Report(pane, chatEvent.IsError && chatEvent.Summary != "error_during_execution" ? "error" : "done", chatEvent.IsError ? "Interrompu." : "Tour terminé", chatEvent.Text);
                break;
        }

        _broadcast(new { type = "chat.event", pane, @event = chatEvent });
    }

    private void OnExit(string pane, int code) => _broadcast(new { type = "chat.exited", pane, code });

    private void Report(string pane, string state, string message, string? detail)
    {
        try
        {
            _states.Report(pane, state, message, detail);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
