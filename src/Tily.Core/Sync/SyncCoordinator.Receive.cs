using Tily.Core.Session;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    private static readonly HashSet<string> RefusalMessages = new(
        [
            SyncMessages.Undecryptable,
            SyncMessages.BadSignature,
            SyncMessages.UnknownDevice,
            SyncMessages.Rollback,
            SyncMessages.VersionJump,
            SyncMessages.ConcurrentVersion,
            SyncMessages.TooLarge,
            SyncMessages.Invalid,
            SyncMessages.NewerFormat
        ],
        StringComparer.Ordinal);

    public async Task<SyncFetchResultModel> FetchAsync(SyncFetchRequestModel request, CancellationToken token)
    {
        var registry = await engine.RefreshRegistryAsync(token);
        if (registry.ThisDeviceRemoved)
        {
            return new SyncFetchResultModel(registry, null, [], []);
        }

        var departure = await AdoptDepartureAsync(request.Settings, token);
        var sync = AdoptGenesis(registry);
        var downloads = new SyncDownloads(departure);
        foreach (var category in sync.Categories.Included())
        {
            await downloads.TryAsync(category, () => engine.DownloadAsync(category, sync.AcceptedFor(category), sync.MinimumFor(category), token));
        }

        var reinstate = downloads.Received.Count == 0 && !request.Automatic;
        if (reinstate)
        {
            foreach (var category in ReinstatedCategories(request.Settings, sync).Except(downloads.Refused))
            {
                await downloads.TryAsync(category, () => engine.DownloadAcceptedAsync(category, sync.AcceptedFor(category)!, sync.MinimumFor(category), token));
            }
        }

        if (downloads.Alerts.Count > 0)
        {
            Update(current => current with { Alerts = [.. current.Alerts.Where(alert => alert.Kind != SyncAlertKind.StaleKey), new SyncAlertModel(SyncAlertKind.StaleKey, time.GetUtcNow())] });
        }

        var warnings = downloads.Warnings;
        var pending = downloads.Received.Count == 0 ? null : PendingOf(request, registry, sync, downloads.Received, warnings, reinstate);
        return new SyncFetchResultModel(registry, pending, warnings, downloads.Alerts, pending is null && warnings.Count == 0);
    }

    private SyncPendingModel? PendingOf(
        SyncFetchRequestModel request,
        SyncRegistryUpdateModel registry,
        SyncSettingsModel sync,
        IReadOnlyDictionary<SyncCategory, SyncReceivedModel> downloads,
        List<string> warnings,
        bool reinstate)
    {
        var preferences = Received(downloads, SyncCategory.Preferences, warnings, bytes => SyncJson.Read<SyncPreferencesPayloadModel>(bytes), SyncPreferencesCodec.Validate);
        var shortcuts = Received(downloads, SyncCategory.Shortcuts, warnings, bytes => SyncJson.Read<SyncShortcutsPayloadModel>(bytes), payload => SyncShortcutsCodec.Validate(payload));
        var exports = ReadExports(request.Settings, sync, sync.Categories.Included(), null);
        var reception = SessionOf(request, sync, downloads, exports, warnings);
        var applicable = new List<SyncCategory>();
        if (preferences is not null)
        {
            applicable.Add(SyncCategory.Preferences);
        }

        if (shortcuts is not null)
        {
            applicable.Add(SyncCategory.Shortcuts);
        }

        if (reception.Import is { } import)
        {
            if (!reception.Kept)
            {
                applicable.Add(SyncCategory.Session);
            }

            applicable.AddRange(import.Applied);
            warnings.AddRange(import.Warnings);
        }

        if (applicable.Count == 0)
        {
            return null;
        }

        var received = applicable.Order().ToDictionary(category => category, category => new SyncReceivedVersionModel(downloads[category].Version, downloads[category].Blob, downloads[category].Emitter));
        var (merge, mergeRefused) = MergeOf(exports.Session, reception.Alone);
        var id = Guid.NewGuid().ToString("N");
        var emitter = downloads[received.ContainsKey(SyncCategory.Session) ? SyncCategory.Session : received.Keys.First()].Emitter;
        var device = registry.Devices.FirstOrDefault(candidate => string.Equals(candidate.Id, emitter, StringComparison.Ordinal));
        var preview = SyncPreviewBuilder.Build(new SyncPreviewInputModel
        {
            Id = id,
            FromName = device?.Name ?? SyncCoordinatorMessages.UnknownDevice,
            FromFingerprint = device?.Fingerprint ?? string.Empty,
            Automatic = request.Automatic,
            Categories = received.Select(entry => new SyncPreviewCategoryInputModel(
                entry.Key,
                entry.Value.Version,
                entry.Key is SyncCategory.Preferences or SyncCategory.Shortcuts ? exports.Payload(entry.Key, 0) : null,
                entry.Key is SyncCategory.Preferences or SyncCategory.Shortcuts ? downloads[entry.Key].Payload : null)).ToList(),
            LocalSession = exports.Session,
            Session = reception.Import,
            Merge = merge,
            MergeRefused = mergeRefused,
            Reinstate = reinstate,
            RunningPanes = request.RunningPanes ?? [],
            DetachedWindows = request.DetachedWindows,
            Conflicts = reinstate ? [] : received.Keys.Where(category => IsLocallyChanged(category, exports, sync)).ToList(),
            Warnings = warnings.Distinct(StringComparer.Ordinal).ToList()
        });
        return new SyncPendingModel
        {
            Id = id,
            Preview = preview,
            Received = received,
            Preferences = preferences,
            Shortcuts = shortcuts,
            Session = reception.Import,
            ReceivedSession = merge is null ? null : reception.Alone,
            Reinstate = reinstate,
            SessionKept = reception.Kept,
            SessionVersion = reception.SessionVersion,
            LocalStructure = exports.Structure
        };
    }

    private SyncReceptionModel SessionOf(
        SyncFetchRequestModel request,
        SyncSettingsModel sync,
        IReadOnlyDictionary<SyncCategory, SyncReceivedModel> downloads,
        SyncLocalExports exports,
        List<string> warnings)
    {
        var session = Received(downloads, SyncCategory.Session, warnings, bytes => SyncJson.Read<SyncSessionPayloadModel>(bytes), _ => { });
        var extras = new SyncReceivedExtrasModel
        {
            Addresses = Received(downloads, SyncCategory.Addresses, warnings, bytes => SyncJson.Read<SyncAddressesPayloadModel>(bytes), _ => { }),
            Notes = Received(downloads, SyncCategory.Notes, warnings, bytes => SyncJson.Read<SyncNotesPayloadModel>(bytes), _ => { }),
            Text = Received(downloads, SyncCategory.Text, warnings, bytes => SyncJson.Read<SyncTextPayloadModel>(bytes), _ => { })
        };
        var paths = PathContext(request.Settings, sync.ApprovedFolders);
        if (session is not null)
        {
            var version = downloads[SyncCategory.Session].Version;
            try
            {
                var attached = extras with { SessionVersion = version };
                var import = SyncSessionCodec.Import(session, attached, exports.Session, paths, sync.AcceptedUrls);
                var alone = exports.Session is null ? null : SyncSessionCodec.Import(session, attached, null, paths, sync.AcceptedUrls);
                return new SyncReceptionModel(import, false, version, alone);
            }
            catch (SyncException exception)
            {
                warnings.Add(SyncCoordinatorMessages.Refused(SyncCategory.Session, exception.Message));
            }
        }

        if (extras.Addresses is null && extras.Notes is null && extras.Text is null)
        {
            return SyncReceptionModel.None;
        }

        var accepted = sync.AcceptedFor(SyncCategory.Session);
        var local = exports.Session;
        var sessionVersion = accepted is not null && local is not null && IsStructureKept(accepted, exports) ? accepted.Version : -1;
        if (local is null)
        {
            warnings.Add(exports.SessionError ?? SyncCoordinatorMessages.LocalSessionUnreadable);
            return SyncReceptionModel.None;
        }

        try
        {
            var import = SyncSessionCodec.ImportExtras(local, extras with { SessionVersion = sessionVersion }, sync.AcceptedUrls);
            if (import.Applied.Count > 0)
            {
                return new SyncReceptionModel(import, true, sessionVersion, null);
            }

            warnings.AddRange(import.Warnings);
            return SyncReceptionModel.None;
        }
        catch (SyncException exception)
        {
            warnings.Add(SyncCoordinatorMessages.Refused(SyncCategory.Session, exception.Message));
            return SyncReceptionModel.None;
        }
    }

    private bool IsStructureKept(SyncAcceptedModel accepted, SyncLocalExports exports)
    {
        if (_structure.Load() is { } structure && structure.SessionVersion == accepted.Version)
        {
            return string.Equals(structure.Structure, exports.Structure, StringComparison.Ordinal);
        }

        return string.Equals(exports.Fingerprint(SyncCategory.Session), accepted.Fingerprint, StringComparison.Ordinal);
    }

    private static bool IsLocallyChanged(SyncCategory category, SyncLocalExports exports, SyncSettingsModel sync) =>
        sync.AcceptedFor(category) is { } accepted
        && exports.Fingerprint(category) is { } fingerprint
        && !string.Equals(fingerprint, accepted.Fingerprint, StringComparison.Ordinal);

    private static T? Received<T>(
        IReadOnlyDictionary<SyncCategory, SyncReceivedModel> downloads,
        SyncCategory category,
        List<string> warnings,
        Func<byte[], T> read,
        Action<T> validate)
        where T : class
    {
        if (!downloads.TryGetValue(category, out var received))
        {
            return null;
        }

        try
        {
            var payload = read(received.Payload);
            validate(payload);
            return payload;
        }
        catch (SyncException exception)
        {
            warnings.Add(SyncCoordinatorMessages.Refused(category, exception.Message));
            return null;
        }
    }

    private sealed class SyncDownloads(IEnumerable<string> warnings)
    {
        public Dictionary<SyncCategory, SyncReceivedModel> Received { get; } = [];

        public List<string> Warnings { get; } = [.. warnings];

        public List<SyncAlertKind> Alerts { get; } = [];

        public HashSet<SyncCategory> Refused { get; } = [];

        public async Task TryAsync(SyncCategory category, Func<Task<SyncReceivedModel?>> download)
        {
            try
            {
                if (await download() is { } received)
                {
                    Received[category] = received;
                }
            }
            catch (SyncStaleKeyException exception)
            {
                Refuse(category, exception.Message);
                Alerts.Add(SyncAlertKind.StaleKey);
            }
            catch (SyncException exception) when (RefusalMessages.Contains(exception.Message))
            {
                Refuse(category, exception.Message);
            }
        }

        private void Refuse(SyncCategory category, string reason)
        {
            Warnings.Add(SyncCoordinatorMessages.Refused(category, reason));
            Refused.Add(category);
        }
    }

    private sealed record SyncReceptionModel(SyncSessionImportModel? Import, bool Kept, long SessionVersion, SyncSessionImportModel? Alone)
    {
        public static readonly SyncReceptionModel None = new(null, false, 0, null);
    }
}
