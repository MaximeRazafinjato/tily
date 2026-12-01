using System.Text.Json.Serialization;

namespace Tily.Core.Atelier;

[JsonConverter(typeof(JsonStringEnumConverter<MissionKind>))]
public enum MissionKind
{
    [JsonStringEnumMemberName("research")] Research,
    [JsonStringEnumMemberName("tool")] Tool
}

[JsonConverter(typeof(JsonStringEnumConverter<MissionAutonomy>))]
public enum MissionAutonomy
{
    [JsonStringEnumMemberName("all")] All,
    [JsonStringEnumMemberName("edits")] Edits,
    [JsonStringEnumMemberName("ask")] Ask
}

public sealed record MissionFolderModel(string Folder, string Name, string Command, string Prompt);

public sealed record MissionAgentFolderModel(string Folder, string Name, string Command, string Prompt);

public sealed class MissionException(string message) : Exception(message);
