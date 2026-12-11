using System.Text.Json.Serialization;

namespace Tily.Core.Sync;

[JsonConverter(typeof(JsonStringEnumConverter<SyncReleaseKind>))]
public enum SyncReleaseKind
{
    [JsonStringEnumMemberName("workspace")] Workspace,
    [JsonStringEnumMemberName("group")] Group,
    [JsonStringEnumMemberName("tab")] Tab,
    [JsonStringEnumMemberName("workspaceNote")] WorkspaceNote,
    [JsonStringEnumMemberName("groupNote")] GroupNote,
    [JsonStringEnumMemberName("paneText")] PaneText,
    [JsonStringEnumMemberName("paneUrl")] PaneUrl
}
