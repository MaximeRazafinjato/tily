using Tily.Core.Session;
using Tily.Core.Sync.Content;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    private static (SyncSessionMergeModel? Merge, string? Refused) MergeOf(SessionModel? local, SyncSessionImportModel? received)
    {
        if (local is null || received is null)
        {
            return (null, null);
        }

        try
        {
            return (SyncSessionCodec.Merge(local, received), null);
        }
        catch (SyncException exception)
        {
            return (null, exception.Message);
        }
    }

    private SyncSessionImportModel? ImportFor(SyncPendingModel pending, SyncApplyMode mode)
    {
        if (mode == SyncApplyMode.Replace)
        {
            return pending.Session;
        }

        if (pending.ReceivedSession is not { } received)
        {
            throw new SyncException(SyncCoordinatorMessages.MergeUnavailable);
        }

        var local = SyncLocalExports.ReadSession(dataDirectory);
        if (local is null || !string.Equals(pending.LocalStructure, SyncLocalExports.StructureOf(local), StringComparison.Ordinal))
        {
            throw new SyncException(SyncCoordinatorMessages.LocalSessionChanged);
        }

        return SyncSessionCodec.Merge(local, received)?.Import ?? throw new SyncException(SyncCoordinatorMessages.MergeUnavailable);
    }
}
