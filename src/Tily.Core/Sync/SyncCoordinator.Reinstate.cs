using Tily.Core.Settings;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    private IReadOnlyList<SyncCategory> ReinstatedCategories(SettingsModel local, SyncSettingsModel sync)
    {
        var included = sync.Categories.Included();
        var exports = ReadExports(local, sync, included, null);
        var changed = included.Where(category => category != SyncCategory.Text && (IsLocallyChanged(category, exports, sync) || IsSessionUnsendable(category, exports, sync))).ToList();
        if (changed.Contains(SyncCategory.Session))
        {
            changed.AddRange(included.Where(category => SyncCategories.DependsOnSession(category) && !changed.Contains(category) && sync.AcceptedFor(category) is not null));
        }

        return changed;
    }

    private static bool IsSessionUnsendable(SyncCategory category, SyncLocalExports exports, SyncSettingsModel sync) =>
        category == SyncCategory.Session
        && sync.AcceptedFor(category) is not null
        && exports.Session is not null
        && exports.SessionExport is null;
}
