using System.Text.Json.Serialization;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

[JsonConverter(typeof(LenientStringEnumConverter<SyncMode>))]
public enum SyncMode
{
    [JsonStringEnumMemberName("manual")] Manual,
    [JsonStringEnumMemberName("automatic")] Automatic
}

[JsonConverter(typeof(LenientStringEnumConverter<SyncDeviceNoticeMethod>))]
public enum SyncDeviceNoticeMethod
{
    [JsonStringEnumMemberName("code")] Code,
    [JsonStringEnumMemberName("passphrase")] Passphrase,
    [JsonStringEnumMemberName("recovery")] Recovery
}

[JsonConverter(typeof(LenientStringEnumConverter<SyncAlertKind>))]
public enum SyncAlertKind
{
    [JsonStringEnumMemberName("diverged")] Diverged,
    [JsonStringEnumMemberName("staleKey")] StaleKey
}

[JsonConverter(typeof(LenientStringEnumConverter<SyncDisconnectReason>))]
public enum SyncDisconnectReason
{
    [JsonStringEnumMemberName("revoked")] Revoked
}
