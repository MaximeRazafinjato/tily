using System.Text.Json;
using System.Text.Json.Serialization;
using Tily.Core.Session;

namespace Tily.Host.Bridge;

[JsonConverter(typeof(LenientStringEnumConverter<SyncFeedPhase>))]
public enum SyncFeedPhase
{
    [JsonStringEnumMemberName("unavailable")] Unavailable,
    [JsonStringEnumMemberName("disconnected")] Disconnected,
    [JsonStringEnumMemberName("connecting")] Connecting,
    [JsonStringEnumMemberName("needsPairing")] NeedsPairing,
    [JsonStringEnumMemberName("pairing")] Pairing,
    [JsonStringEnumMemberName("ready")] Ready,
    [JsonStringEnumMemberName("remoteMissing")] RemoteMissing,
    [JsonStringEnumMemberName("removed")] Removed,
    [JsonStringEnumMemberName("keysLost")] KeysLost,
    [JsonStringEnumMemberName("diverged")] Diverged
}

[JsonConverter(typeof(LenientStringEnumConverter<SyncFeedOperation>))]
public enum SyncFeedOperation
{
    [JsonStringEnumMemberName("sending")] Sending,
    [JsonStringEnumMemberName("receiving")] Receiving,
    [JsonStringEnumMemberName("applying")] Applying,
    [JsonStringEnumMemberName("pairing")] Pairing,
    [JsonStringEnumMemberName("rotating")] Rotating,
    [JsonStringEnumMemberName("disconnecting")] Disconnecting,
    [JsonStringEnumMemberName("republishing")] Republishing
}

internal static class SyncCommandValues
{
    public static T Parse<T>(string? value) where T : struct, Enum
    {
        var expected = JsonSerializer.Serialize(value ?? string.Empty, HostBridge.JsonOptions);
        foreach (var candidate in Enum.GetValues<T>())
        {
            if (string.Equals(JsonSerializer.Serialize(candidate, HostBridge.JsonOptions), expected, StringComparison.Ordinal))
            {
                return candidate;
            }
        }

        throw new InvalidOperationException(SyncFeedMessages.InvalidValue);
    }
}
