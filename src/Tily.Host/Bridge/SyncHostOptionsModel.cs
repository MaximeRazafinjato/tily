using Tily.Core.Settings;
using Tily.Core.Sync.Google;

namespace Tily.Host.Bridge;

public sealed record SyncHostOptionsModel(
    string DataDirectory,
    string Version,
    GoogleClientModel Client,
    string? FakeDriveDirectory,
    Func<SettingsModel> Settings,
    Action ReloadSettings,
    Func<int> DetachedWindows,
    Func<IReadOnlyCollection<string>> RunningPanes,
    Action<object> PostMain,
    Action<object> Broadcast,
    Action Activate,
    Action<string> CopySecret,
    Action<string, string> SaveRecoveryKey);
