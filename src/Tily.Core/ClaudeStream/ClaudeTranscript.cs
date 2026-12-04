using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Tily.Core.ClaudeStream;

public static class ClaudeTranscript
{
    public const int MaxEvents = 300;
    private const int MaxLineChars = 2_000_000;
    private const string InterruptedMarker = "[Request interrupted by user";
    private static readonly HashSet<ChatEventKind> AssistantKinds = [ChatEventKind.Text, ChatEventKind.Tool];
    private static readonly HashSet<ChatEventKind> UserKinds = [ChatEventKind.ToolResult, ChatEventKind.Interrupted];

    public static IReadOnlyList<ChatEventModel> Read(string file)
    {
        var events = new Queue<ChatEventModel>();
        using var stream = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        using var reader = new StreamReader(stream, Encoding.UTF8);
        while (reader.ReadLine() is { } line)
        {
            foreach (var chatEvent in Events(line))
            {
                events.Enqueue(chatEvent);
                if (events.Count > MaxEvents)
                {
                    events.Dequeue();
                }
            }
        }

        return [.. events];
    }

    public static IReadOnlyList<ChatEventModel> Events(string line)
    {
        if (line.Length > MaxLineChars || !(line.Contains("\"user\"", StringComparison.Ordinal) || line.Contains("\"assistant\"", StringComparison.Ordinal)))
        {
            return [];
        }

        JsonObject? entry;
        try
        {
            entry = JsonNode.Parse(line) as JsonObject;
        }
        catch (JsonException)
        {
            return [];
        }

        if (entry is null || Flag(entry, "isMeta") || Flag(entry, "isSidechain"))
        {
            return [];
        }

        return Text(entry, "type") switch
        {
            "assistant" => ClaudeStreamParser.Parse(line).Where(chatEvent => AssistantKinds.Contains(chatEvent.Kind)).ToList(),
            "user" => [.. UserTexts(entry).Select(text => new ChatEventModel(ChatEventKind.UserText) { Text = text }), .. ClaudeStreamParser.Parse(line).Where(chatEvent => UserKinds.Contains(chatEvent.Kind))],
            _ => []
        };
    }

    private static IEnumerable<string> UserTexts(JsonObject entry)
    {
        var content = entry["message"]?["content"];
        var texts = content switch
        {
            JsonValue value when value.TryGetValue<string>(out var text) => [text],
            JsonArray blocks => blocks.OfType<JsonObject>().Where(block => Text(block, "type") == "text").Select(block => Text(block, "text") ?? string.Empty),
            _ => []
        };
        return texts.Where(IsTyped);
    }

    private static bool IsTyped(string text)
    {
        var trimmed = text.TrimStart();
        return trimmed.Length > 0 && !trimmed.StartsWith('<') && !trimmed.StartsWith(InterruptedMarker, StringComparison.Ordinal);
    }

    private static string? Text(JsonObject node, string name) => node[name] is JsonValue value && value.TryGetValue<string>(out var text) ? text : null;

    private static bool Flag(JsonObject node, string name) => node[name] is JsonValue value && value.TryGetValue<bool>(out var flag) && flag;
}
