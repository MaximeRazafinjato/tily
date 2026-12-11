using System.Text.Json.Serialization;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

[JsonConverter(typeof(LenientStringEnumConverter<SyncRescuePhase>))]
public enum SyncRescuePhase
{
    [JsonStringEnumMemberName("sent")] Sent,
    [JsonStringEnumMemberName("applied")] Applied,
    [JsonStringEnumMemberName("saved")] Saved
}

public sealed record SyncRescueModel(long Request, string Backup, DateTimeOffset At, SyncRescuePhase Phase, int Startups)
{
    public const int UnstableStartups = 2;

    [JsonIgnore]
    public bool NeedsRescue => Phase != SyncRescuePhase.Saved || Startups >= UnstableStartups;

    [JsonIgnore]
    public bool IsStable => Phase == SyncRescuePhase.Saved && Startups >= 1;

    public bool IsValid() =>
        Request >= 0
        && SyncBackupStore.IsValidId(Backup)
        && Enum.IsDefined(Phase)
        && Startups >= 0;
}
