using System.Text.Json;

namespace Tily.Core.Mcp;

public static class McpAtelier
{
    public const string Mission = "atelierMission";
    public const string AgentStart = "atelierAgentStart";
    public const string Agents = "atelierAgents";
    public const string AgentMessage = "atelierAgentMessage";
    public const string AgentWait = "atelierAgentWait";
    public const string AgentStop = "atelierAgentStop";
    public const string MissionDone = "atelierMissionDone";
    public const string TaskStep = "atelierTaskStep";
    public const string LotPropose = "atelierLotPropose";
    public const string TimeoutArgument = "timeoutSeconds";
    public const int DefaultWaitSeconds = 600;
    public const int MaxWaitSeconds = 1800;
    private static readonly TimeSpan AnswerMargin = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan StartAnswerTimeout = TimeSpan.FromSeconds(30);

    public static int WaitSeconds(int requested) => Math.Clamp(requested, 1, MaxWaitSeconds);

    public static TimeSpan? AnswerTimeout(string tool, JsonElement? arguments) => tool switch
    {
        AgentWait => TimeSpan.FromSeconds(WaitSeconds(RequestedSeconds(arguments))) + AnswerMargin,
        AgentStart => StartAnswerTimeout,
        _ => null
    };

    private static int RequestedSeconds(JsonElement? arguments) =>
        arguments is { ValueKind: JsonValueKind.Object } values && values.TryGetProperty(TimeoutArgument, out var timeout) && timeout.ValueKind == JsonValueKind.Number && timeout.TryGetInt32(out var seconds)
            ? seconds
            : DefaultWaitSeconds;
}
