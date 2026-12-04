using System.Text.Json.Nodes;

namespace Tily.Core.ClaudeStream;

public static class ClaudeStreamInput
{
    public const int MaxMessageChars = 100_000;

    public static IReadOnlyList<string> Arguments(string permissionMode, string? resumeSession, string? mcpConfig, IReadOnlyList<string>? allowedTools = null)
    {
        List<string> arguments = ["-p", "--input-format", "stream-json", "--output-format", "stream-json", "--verbose", "--include-partial-messages", "--permission-prompt-tool", "stdio", "--permission-mode", RequireMode(permissionMode)];
        if (resumeSession is not null)
        {
            arguments.AddRange(["--resume", RequireSession(resumeSession)]);
        }

        if (allowedTools is { Count: > 0 })
        {
            arguments.Add("--allowedTools");
            arguments.AddRange(allowedTools);
        }

        if (mcpConfig is not null)
        {
            arguments.AddRange(["--mcp-config", mcpConfig]);
        }

        return arguments;
    }

    public static string UserMessage(string text)
    {
        var body = text?.Trim() ?? string.Empty;
        if (body.Length is 0 or > MaxMessageChars)
        {
            throw new InvalidOperationException($"Écrivez un message ({MaxMessageChars} caractères au plus).");
        }

        return new JsonObject
        {
            ["type"] = "user",
            ["message"] = new JsonObject { ["role"] = "user", ["content"] = body },
            ["parent_tool_use_id"] = null
        }.ToJsonString();
    }

    public static string Allow(string requestId, JsonNode? input) => Response(requestId, new JsonObject { ["behavior"] = "allow", ["updatedInput"] = input?.DeepClone() ?? new JsonObject() });

    public static string Deny(string requestId, string message) => Response(requestId, new JsonObject { ["behavior"] = "deny", ["message"] = string.IsNullOrWhiteSpace(message) ? "Refusé dans Tily." : message.Trim() });

    public static string Answer(string requestId, JsonNode? questions, IReadOnlyDictionary<string, string> answers)
    {
        var input = questions?.DeepClone() as JsonObject ?? new JsonObject();
        var given = new JsonObject();
        foreach (var (question, answer) in answers)
        {
            given[question] = answer;
        }

        input["answers"] = given;
        return Response(requestId, new JsonObject { ["behavior"] = "allow", ["updatedInput"] = input });
    }

    public static string Interrupt(string requestId) =>
        new JsonObject { ["type"] = "control_request", ["request_id"] = RequireId(requestId), ["request"] = new JsonObject { ["subtype"] = "interrupt" } }.ToJsonString();

    private static string Response(string requestId, JsonObject response) =>
        new JsonObject
        {
            ["type"] = "control_response",
            ["response"] = new JsonObject { ["subtype"] = "success", ["request_id"] = RequireId(requestId), ["response"] = response }
        }.ToJsonString();

    private static string RequireId(string requestId) =>
        !string.IsNullOrWhiteSpace(requestId) && requestId.Length <= 200 && !requestId.Any(char.IsControl) ? requestId : throw new InvalidOperationException("Demande de Claude invalide.");

    private static string RequireMode(string mode) =>
        mode is "default" or "acceptEdits" or "plan" or "bypassPermissions" ? mode : throw new InvalidOperationException($"Mode d’autorisation inconnu : « {mode} ».");

    private static string RequireSession(string session) =>
        Guid.TryParseExact(session, "D", out _) ? session : throw new InvalidOperationException("Identifiant de conversation Claude invalide.");
}
