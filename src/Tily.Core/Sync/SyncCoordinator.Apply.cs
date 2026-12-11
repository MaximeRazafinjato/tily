using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    private SyncAwaitingSessionModel? _awaiting;

    public SyncApplicationModel Apply(SyncPendingModel pending, bool validate, long request, SyncApplyMode mode = SyncApplyMode.Replace)
    {
        var sync = Settings();
        RequireCurrent(pending, sync);
        var import = ImportFor(pending, mode);
        var received = import is null ? SyncQuarantineModel.Empty : validate ? new SyncQuarantineModel { TextPanes = import.Quarantine.TextPanes } : import.Quarantine;
        _ = sync.Quarantine.Merge(received);
        var backup = backups.Create(SyncCoordinatorMessages.ApplyReason, pending.Received.Keys.ToList(), sync.Quarantine);
        if (import is not null)
        {
            _marker.Write(new SyncRescueModel(request, backup.Id, time.GetUtcNow(), SyncRescuePhase.Sent, 0));
        }

        (bool SettingsChanged, SyncSettingsModel Saved) applied;
        try
        {
            applied = ApplySettings(pending, received);
        }
        catch
        {
            if (import is not null)
            {
                _marker.Delete();
            }

            throw;
        }

        _awaiting = import is null
            ? null
            : new SyncAwaitingSessionModel(
                pending.SessionVersion,
                mode == SyncApplyMode.Merge,
                pending.Received.Where(entry => entry.Key == SyncCategory.Session || SyncCategories.DependsOnSession(entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value));
        return new SyncApplicationModel(
            backup.Id,
            pending.Received.Keys.Order().ToList(),
            applied.SettingsChanged,
            import?.Session,
            import?.Text ?? new Dictionary<string, string>(),
            applied.Saved.Quarantine,
            import?.Warnings ?? []);
    }

    private (bool SettingsChanged, SyncSettingsModel Saved) ApplySettings(SyncPendingModel pending, SyncQuarantineModel received)
    {
        var settingsChanged = false;
        var accepted = new Dictionary<SyncCategory, SyncAcceptedModel>();
        if (pending.Preferences is { } preferences)
        {
            var result = SyncPreferencesCodec.Apply(preferences, dataDirectory);
            settingsChanged |= result.Changed;
            accepted[SyncCategory.Preferences] = AcceptedOf(pending.Received[SyncCategory.Preferences], SyncLocalExports.FingerprintOf(result.Applied));
        }

        if (pending.Shortcuts is { } shortcuts)
        {
            var result = SyncShortcutsCodec.Apply(shortcuts, dataDirectory);
            settingsChanged |= result.Changed;
            accepted[SyncCategory.Shortcuts] = AcceptedOf(pending.Received[SyncCategory.Shortcuts], SyncLocalExports.FingerprintOf(result.Applied));
        }

        var pendingUrls = pending.Session?.PendingUrls ?? new Dictionary<string, string>();
        var saved = Update(current => accepted.Aggregate(current, (model, entry) => model.WithAccepted(entry.Key, entry.Value)) with
        {
            Quarantine = current.Quarantine.Merge(received),
            PendingUrls = MergedUrls(current.PendingUrls, pendingUrls)
        });
        return (settingsChanged, saved);
    }

    public void SessionApplied(SessionModel appliedSession, SettingsModel local)
    {
        if (_awaiting is not { } awaiting)
        {
            return;
        }

        _awaiting = null;
        var sync = Settings();
        if (!sync.HasGenesis())
        {
            return;
        }

        if (awaiting.Merged)
        {
            Update(current => awaiting.Received.Aggregate(current, (model, entry) => model.WithAccepted(entry.Key, AcceptedOf(entry.Value, entry.Value.Blob))));
            _structure.Delete();
            return;
        }

        var exports = ReadExports(local, sync, sync.Categories.Included(), appliedSession);
        var accepted = awaiting.Received.Where(entry => exports.Fingerprint(entry.Key) is not null).ToList();
        Update(current => accepted.Aggregate(current, (model, entry) => model.WithAccepted(entry.Key, AcceptedOf(entry.Value, exports.Fingerprint(entry.Key)!))));
        _structure.Save(awaiting.SessionVersion, exports.Structure);
        _structure.Carry(accepted.Select(entry => entry.Key).Where(SyncCategories.DependsOnSession), awaiting.SessionVersion);
    }

    public SyncApplicationModel Restore(string backupId)
    {
        var content = backups.Read(backupId);
        var sync = Settings();
        _ = sync.Quarantine.Merge(content.Quarantine);
        var backup = backups.Create(SyncCoordinatorMessages.RestoreReason, content.Backup.Categories, sync.Quarantine);
        var settingsChanged = false;
        foreach (var (fileName, bytes) in content.SettingsFiles.Where(file => SyncBackupStore.SettingsFileNames.Contains(file.Key, StringComparer.Ordinal)))
        {
            var path = Path.Combine(dataDirectory, fileName);
            if (!File.Exists(path) || !File.ReadAllBytes(path).AsSpan().SequenceEqual(bytes))
            {
                AtomicFile.Write(path, bytes);
                settingsChanged = true;
            }
        }

        _awaiting = null;
        var saved = Update(current => current with { Quarantine = current.Quarantine.Merge(content.Quarantine) });
        var warnings = new List<string>();
        if (content.Session is null)
        {
            warnings.Add(SyncCoordinatorMessages.BackupWithoutSession);
        }

        if (content.Backup.TextOmitted)
        {
            warnings.Add(SyncCoordinatorMessages.BackupTextOmitted);
        }

        var panes = content.Session is null ? new HashSet<string>() : SyncQuarantineModel.IdsOf(content.Session).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var text = content.Text.Where(entry => panes.Contains(entry.Key)).ToDictionary(entry => entry.Key, entry => entry.Value, StringComparer.OrdinalIgnoreCase);
        return new SyncApplicationModel(backup.Id, content.Backup.Categories, settingsChanged, content.Session, text, saved.Quarantine, warnings);
    }

    private static Dictionary<string, string> MergedUrls(IReadOnlyDictionary<string, string> current, IReadOnlyDictionary<string, string> added)
    {
        var merged = new Dictionary<string, string>(current, StringComparer.OrdinalIgnoreCase);
        foreach (var (paneId, url) in added)
        {
            merged[paneId] = url;
        }

        return merged;
    }

    private void RequireCurrent(SyncPendingModel pending, SyncSettingsModel sync)
    {
        if (!sync.HasGenesis())
        {
            throw new SyncException(SyncCoordinatorMessages.MissingGenesis);
        }

        if (pending.Reinstate ? pending.Received.Any(entry => !IsAccepted(entry.Key, entry.Value, sync)) : pending.Received.Any(entry => entry.Value.Version <= (sync.AcceptedFor(entry.Key)?.Version ?? 0)))
        {
            throw new SyncException(SyncCoordinatorMessages.OutdatedPreview);
        }

        if (pending.SessionKept && !string.Equals(pending.LocalStructure, SyncLocalExports.StructureOf(SyncLocalExports.ReadSession(dataDirectory)), StringComparison.Ordinal))
        {
            throw new SyncException(SyncCoordinatorMessages.LocalSessionChanged);
        }
    }

    private static bool IsAccepted(SyncCategory category, SyncReceivedVersionModel received, SyncSettingsModel sync) =>
        sync.AcceptedFor(category) is { } accepted
        && accepted.Version == received.Version
        && string.Equals(accepted.Blob, received.Blob, StringComparison.Ordinal);

    private sealed record SyncAwaitingSessionModel(long SessionVersion, bool Merged, IReadOnlyDictionary<SyncCategory, SyncReceivedVersionModel> Received);
}
