using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tily.Core.ClaudeStream;

public static class ClaudeStreamParser
{
    public const int MaxResultChars = 4000;
    private const string InterruptedMarker = "[Request interrupted by user";
    private const string QuestionTool = "AskUserQuestion";
    private const string PlanTool = "ExitPlanMode";
    private static readonly HashSet<string> SilentTools = [QuestionTool, PlanTool, "ToolSearch"];
    private static readonly string[] SummaryFields = ["command", "file_path", "path", "pattern", "url", "query", "description", "prompt"];

    public static IReadOnlyList<ChatEventModel> Parse(string line)
    {
        JsonNode? root;
        try
        {
            root = JsonNode.Parse(line);
        }
        catch (JsonException)
        {
            return [];
        }

        if (root is not JsonObject message)
        {
            return [];
        }

        return Text(message, "type") switch
        {
            "system" when Text(message, "subtype") == "init" => [new ChatEventModel(ChatEventKind.Started) { SessionId = Text(message, "session_id"), Text = Text(message, "permissionMode") }],
            "assistant" => Assistant(message),
            "user" => User(message),
            "stream_event" => Delta(message),
            "control_request" => ControlRequest(message),
            "result" => [new ChatEventModel(ChatEventKind.Finished) { SessionId = Text(message, "session_id"), IsError = Flag(message, "is_error"), Text = Clip(Text(message, "result")), Summary = Text(message, "subtype") }],
            _ => []
        };
    }

    public static string SummaryOf(string? toolName, JsonNode? input)
    {
        if (input is not JsonObject fields)
        {
            return toolName ?? string.Empty;
        }

        foreach (var name in SummaryFields)
        {
            if (fields[name] is JsonValue value && value.TryGetValue<string>(out var text) && text.Length > 0)
            {
                return text.Length > 300 ? text[..300] + "…" : text;
            }
        }

        return toolName ?? string.Empty;
    }

    private static List<ChatEventModel> Assistant(JsonObject message)
    {
        var subagent = message["parent_tool_use_id"] is JsonValue;
        return Blocks(message).SelectMany(block => Text(block, "type") switch
        {
            "text" when Text(block, "text") is { Length: > 0 } text => [new ChatEventModel(ChatEventKind.Text) { Text = text, Subagent = subagent }],
            "tool_use" when !SilentTools.Contains(Text(block, "name") ?? string.Empty) => [new ChatEventModel(ChatEventKind.Tool)
            {
                ToolId = Text(block, "id"),
                ToolName = Text(block, "name"),
                Summary = SummaryOf(Text(block, "name"), block["input"]),
                Subagent = subagent
            }],
            _ => Array.Empty<ChatEventModel>()
        }).ToList();
    }

    private static List<ChatEventModel> User(JsonObject message) =>
        Blocks(message).SelectMany(block => Text(block, "type") switch
        {
            "tool_result" => [new ChatEventModel(ChatEventKind.ToolResult) { ToolId = Text(block, "tool_use_id"), IsError = Flag(block, "is_error"), Text = Clip(ResultText(block["content"])) }],
            "text" when Text(block, "text")?.StartsWith(InterruptedMarker, StringComparison.Ordinal) == true => [new ChatEventModel(ChatEventKind.Interrupted)],
            _ => Array.Empty<ChatEventModel>()
        }).ToList();

    private static List<ChatEventModel> Delta(JsonObject message) =>
        message["event"] is JsonObject streamEvent && streamEvent["delta"] is JsonObject delta && Text(delta, "type") == "text_delta" && message["parent_tool_use_id"] is not JsonValue
            ? [new ChatEventModel(ChatEventKind.TextDelta) { Text = Text(delta, "text") }]
            : [];

    private static List<ChatEventModel> ControlRequest(JsonObject message)
    {
        if (message["request"] is not JsonObject request || Text(request, "subtype") != "can_use_tool")
        {
            return [];
        }

        var requestId = Text(message, "request_id");
        var tool = Text(request, "tool_name");
        var input = request["input"]?.DeepClone();
        return tool switch
        {
            QuestionTool => [new ChatEventModel(ChatEventKind.Question) { RequestId = requestId, ToolName = tool, Input = input }],
            PlanTool => [new ChatEventModel(ChatEventKind.Plan) { RequestId = requestId, ToolName = tool, Text = input?["plan"]?.GetValue<string>(), Input = input }],
            _ => [new ChatEventModel(ChatEventKind.Permission)
            {
                RequestId = requestId,
                ToolName = tool,
                ToolId = Text(request, "tool_use_id"),
                Summary = SummaryOf(tool, input),
                Text = Text(request, "description"),
                Input = input
            }]
        };
    }

    private static IEnumerable<JsonObject> Blocks(JsonObject message) =>
        message["message"] is JsonObject inner && inner["content"] is JsonArray blocks ? blocks.OfType<JsonObject>() : [];

    private static string ResultText(JsonNode? content) => content switch
    {
        JsonValue value when value.TryGetValue<string>(out var text) => text,
        JsonArray parts => string.Join("\n", parts.OfType<JsonObject>().Select(part => Text(part, "text")).OfType<string>()),
        _ => string.Empty
    };

    private static string? Clip(string? text) => text is { Length: > MaxResultChars } ? text[..MaxResultChars] + "…" : text;

    private static string? Text(JsonObject node, string name) => node[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static bool Flag(JsonObject node, string name) => node[name] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
}
