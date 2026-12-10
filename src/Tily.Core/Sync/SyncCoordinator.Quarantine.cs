using Tily.Core.Session;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    public SyncQuarantineModel Release(SyncReleaseKind kind, string id) =>
        Update(current => current.Quarantine.Contains(kind, id) ? current with { Quarantine = current.Quarantine.Without(kind, id) } : current).Quarantine;

    public SyncQuarantineModel Inherit(IReadOnlyDictionary<SyncReleaseKind, IReadOnlyDictionary<string, string>> successors) =>
        Update(current =>
        {
            var quarantine = successors.Aggregate(current.Quarantine, (inherited, entry) => inherited.Inherit(entry.Key, entry.Value));
            return ReferenceEquals(quarantine, current.Quarantine) ? current : current with { Quarantine = quarantine };
        }).Quarantine;

    public SyncQuarantineModel ValidateAll() =>
        Update(current => current with { Quarantine = new SyncQuarantineModel { TextPanes = current.Quarantine.TextPanes } }).Quarantine;

    public SyncQuarantineModel Prune(SessionModel session)
    {
        var panes = SyncQuarantineModel.IdsOf(session);
        return Update(current => current with
        {
            Quarantine = current.Quarantine.Within(session),
            PendingUrls = current.PendingUrls.Where(pair => panes.Contains(pair.Key)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase)
        }).Quarantine;
    }

    public string? PendingUrl(string paneId) => Settings().PendingUrls.GetValueOrDefault(paneId);

    public string? AcceptUrl(string paneId)
    {
        string? url = null;
        Update(current =>
        {
            if (!current.PendingUrls.TryGetValue(paneId, out url))
            {
                return current;
            }

            return current with
            {
                AcceptedUrls = [.. current.AcceptedUrls.Where(accepted => !string.Equals(accepted, url, StringComparison.Ordinal)), url],
                PendingUrls = current.PendingUrls.Where(pair => !string.Equals(pair.Key, paneId, StringComparison.OrdinalIgnoreCase)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
                Quarantine = current.Quarantine.Without(SyncReleaseKind.PaneUrl, paneId)
            };
        });
        return url;
    }

    public void ForgetUrl(string paneId) =>
        Update(current => current.PendingUrls.ContainsKey(paneId)
            ? current with { PendingUrls = current.PendingUrls.Where(pair => !string.Equals(pair.Key, paneId, StringComparison.OrdinalIgnoreCase)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase) }
            : current);

    public IReadOnlyList<string> ApproveFolder(string path)
    {
        var folder = SyncPathPolicy.IsLexicallySafe(path) ? SyncPathPolicy.Normalize(path) : throw new SyncException(SyncCoordinatorMessages.InvalidFolder);
        return Update(current => current.ApprovedFolders.Contains(folder, StringComparer.OrdinalIgnoreCase)
            ? current
            : current with { ApprovedFolders = [.. current.ApprovedFolders, folder] }).ApprovedFolders;
    }

    public IReadOnlyList<string> ForgetFolder(string path) =>
        Update(current => current with
        {
            ApprovedFolders = current.ApprovedFolders.Where(folder => !string.Equals(folder, SyncPathPolicy.Normalize(path), StringComparison.OrdinalIgnoreCase)).ToList()
        }).ApprovedFolders;
}
