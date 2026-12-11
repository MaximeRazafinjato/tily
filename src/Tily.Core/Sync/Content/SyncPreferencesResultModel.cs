namespace Tily.Core.Sync.Content;

public sealed record SyncPreferencesResultModel(SyncPreferencesPayloadModel Applied, bool AppearanceChanged, bool NotificationsChanged, bool GitChanged)
{
    public bool Changed => AppearanceChanged || NotificationsChanged || GitChanged;
}
