using System.Text.Json.Serialization;

namespace Tily.Core.Sync.Registry;

[JsonConverter(typeof(JsonStringEnumConverter<SyncRegistryKind>))]
public enum SyncRegistryKind
{
    [JsonStringEnumMemberName("genesis")] Genesis,
    [JsonStringEnumMemberName("pair")] Pair,
    [JsonStringEnumMemberName("join")] Join,
    [JsonStringEnumMemberName("remove")] Remove,
    [JsonStringEnumMemberName("passphrase")] Passphrase,
    [JsonStringEnumMemberName("recovery")] Recovery,
    [JsonStringEnumMemberName("rename")] Rename
}

[JsonConverter(typeof(JsonStringEnumConverter<SyncEndorsementKind>))]
public enum SyncEndorsementKind
{
    [JsonStringEnumMemberName("recovery")] Recovery,
    [JsonStringEnumMemberName("passphrase")] Passphrase
}

[JsonConverter(typeof(JsonStringEnumConverter<SyncJoinMethod>))]
public enum SyncJoinMethod
{
    [JsonStringEnumMemberName("code")] Code,
    [JsonStringEnumMemberName("passphrase")] Passphrase,
    [JsonStringEnumMemberName("recovery")] Recovery
}
