using Tily.Core.Settings;

namespace Tily.Core.Sync;

public sealed record SyncSendRequestModel(SettingsModel Settings, bool Force = false, bool Automatic = false);
