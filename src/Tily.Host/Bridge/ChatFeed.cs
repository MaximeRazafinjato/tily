using System.Text.Json.Nodes;
using Tily.Core.Agents;
using Tily.Core.Atelier;
using Tily.Core.ClaudeStream;
using Tily.Core.Mcp;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class ChatFeed : IDisposable
{
    private readonly Action<object> _broadcast;
    private readonly AgentStateRepository _states;
    private readonly ClaudeChats _chats;
    private readonly ClaudeConversations _conversations = new();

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
                    Report(pane, "working", "Claude démarre…", null);
                    _chats.Start(StartOf(command, pane));
                    break;
                case "chat.send":
                    Report(pane, "working", "Message envoyé", null);
                    _chats.Write(pane, ClaudeStreamInput.UserMessage(command.Body ?? string.Empty));
                    break;
                case "chat.allow":
                    Report(pane, "working", "Autorisé", null);
                    _chats.Write(pane, ClaudeStreamInput.Allow(command.Id ?? string.Empty, ParseData(command.Data)));
                    break;
                case "chat.deny":
                    Report(pane, "working", "Refusé", null);
                    _chats.Write(pane, ClaudeStreamInput.Deny(command.Id ?? string.Empty, command.Body ?? string.Empty));
                    break;
                case "chat.answer":
                    var answer = AnswerLine(command);
                    Report(pane, "working", "Réponse envoyée", null);
                    _chats.Write(pane, answer);
                    break;
                case "chat.interrupt":
                    _chats.Write(pane, ClaudeStreamInput.Interrupt($"interruption-{Guid.NewGuid():N}"));
                    break;
                case "chat.stop":
                    _chats.Stop(pane);
                    break;
                case "chat.history":
                    PostHistory(pane, command.Id, post);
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

    private void PostHistory(string pane, string? sessionId, Action<object> post) =>
        Task.Run(() =>
        {
            try
            {
                var transcript = _conversations.TranscriptOf(sessionId);
                post(new { type = "chat.history", pane, id = sessionId, events = transcript is null ? [] : ClaudeTranscript.Read(transcript) });
            }
            catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
            {
                post(new { type = "chat.history", pane, id = sessionId, events = Array.Empty<ChatEventModel>() });
            }
        });

    private static ChatStartModel StartOf(BridgeCommandModel command, string pane)
    {
        var profile = command.Kind;
        return profile is null
            ? new ChatStartModel(pane, command.Path ?? string.Empty, command.Mode ?? ClaudeChatProfiles.Mode, command.Id, ClaudeCli.McpConfig, command.Body)
            : new ChatStartModel(pane, command.Path ?? string.Empty, ClaudeChatProfiles.Mode, command.Id, ClaudeCli.McpConfig, command.Body, ClaudeChatProfiles.AllowedTools(profile));
    }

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
