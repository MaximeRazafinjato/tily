using System.Text.Json.Serialization;

namespace Tily.Core.Sync;

[JsonConverter(typeof(JsonStringEnumConverter<SyncApplyMode>))]
public enum SyncApplyMode
{
    [JsonStringEnumMemberName("replace")] Replace,
    [JsonStringEnumMemberName("merge")] Merge
}
