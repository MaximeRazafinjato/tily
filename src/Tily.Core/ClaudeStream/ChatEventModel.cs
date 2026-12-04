using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Tily.Core.ClaudeStream;

[JsonConverter(typeof(JsonStringEnumConverter<ChatEventKind>))]
public enum ChatEventKind
{
    [JsonStringEnumMemberName("started")] Started,
    [JsonStringEnumMemberName("text")] Text,
    [JsonStringEnumMemberName("textDelta")] TextDelta,
    [JsonStringEnumMemberName("tool")] Tool,
    [JsonStringEnumMemberName("toolResult")] ToolResult,
    [JsonStringEnumMemberName("permission")] Permission,
    [JsonStringEnumMemberName("question")] Question,
    [JsonStringEnumMemberName("plan")] Plan,
    [JsonStringEnumMemberName("finished")] Finished,
    [JsonStringEnumMemberName("interrupted")] Interrupted,
    [JsonStringEnumMemberName("userText")] UserText
}

public sealed record ChatEventModel(ChatEventKind Kind)
{
    public string? SessionId { get; init; }

    public string? Text { get; init; }

    public string? ToolId { get; init; }

    public string? ToolName { get; init; }

    public string? Summary { get; init; }

    public string? RequestId { get; init; }

    public bool IsError { get; init; }

    public bool Subagent { get; init; }

    public JsonNode? Input { get; init; }
}
