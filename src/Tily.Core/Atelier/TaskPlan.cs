using System.Text.Json;
using System.Text.RegularExpressions;
using Tily.Core.Agents;
using Tily.Core.Session;

namespace Tily.Core.Atelier;

public static partial class TaskPlan
{
    public const int MaxSteps = 30;
    public const int MaxStepChars = 300;

    private const string PlanTool = "ExitPlanMode";
    private const long MaxTranscriptBytes = 50L * 1024 * 1024;

    public static string? TranscriptOf(string dataDirectory, string? paneId)
    {
        if (paneId is null || !PaneId().IsMatch(paneId))
        {
            return null;
        }

        var file = Path.Combine(dataDirectory, "agents", $"{paneId}.json");
        try
        {
            var state = File.Exists(file) ? JsonSerializer.Deserialize<AgentStateFileModel>(File.ReadAllText(file), SessionRepository.JsonOptions) : null;
            return state?.Transcript is { } transcript && transcript.EndsWith(".jsonl", StringComparison.OrdinalIgnoreCase) && File.Exists(transcript) ? transcript : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static IReadOnlyList<string>? ApprovedSteps(string? transcript)
    {
        if (transcript is null || new FileInfo(transcript).Length > MaxTranscriptBytes)
        {
            return null;
        }

        var plans = new Dictionary<string, string>(StringComparer.Ordinal);
        string? approved = null;
        using var reader = new StreamReader(new FileStream(transcript, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete));
        while (reader.ReadLine() is { } line)
        {
            approved = Approved(line, plans) ?? approved;
        }

        return approved is null ? null : StepsOf(approved);
    }

    public static IReadOnlyList<string> StepsOf(string plan)
    {
        var lines = plan.Replace("\r\n", "\n").Split('\n');
        var numbered = lines.Select(line => NumberedItem().Match(line)).Where(match => match.Success).Select(match => match.Groups[1].Value).ToList();
        var items = numbered.Count > 0 ? numbered : lines.Select(line => BulletItem().Match(line)).Where(match => match.Success).Select(match => match.Groups[1].Value).ToList();
        return items
            .Select(item => Emphasis().Replace(item, string.Empty).Trim())
            .Where(item => item.Length > 0)
            .Select(item => item.Length > MaxStepChars ? item[..(MaxStepChars - 1)] + "…" : item)
            .Take(MaxSteps)
            .ToList();
    }

    private static string? Approved(string line, Dictionary<string, string> plans)
    {
        try
        {
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (!root.TryGetProperty("message", out var message) || !message.TryGetProperty("content", out var content) || content.ValueKind != JsonValueKind.Array)
            {
                return null;
            }

            string? approved = null;
            foreach (var item in content.EnumerateArray())
            {
                var type = Text(item, "type");
                if (type == "tool_use" && Text(item, "name") == PlanTool && item.TryGetProperty("input", out var input) && Text(input, "plan") is { Length: > 0 } plan && Text(item, "id") is { } id)
                {
                    plans[id] = plan;
                }
                else if (type == "tool_result" && Text(item, "tool_use_id") is { } used && plans.TryGetValue(used, out var proposed) && !(item.TryGetProperty("is_error", out var error) && error.ValueKind == JsonValueKind.True))
                {
                    approved = proposed;
                }
            }

            return approved;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    [GeneratedRegex("^[0-9a-f]{32}$")]
    private static partial Regex PaneId();

    [GeneratedRegex(@"^\d+[.)]\s+(.+)$")]
    private static partial Regex NumberedItem();

    [GeneratedRegex(@"^[-*]\s+(.+)$")]
    private static partial Regex BulletItem();

    [GeneratedRegex(@"\*\*|__|`")]
    private static partial Regex Emphasis();
}
