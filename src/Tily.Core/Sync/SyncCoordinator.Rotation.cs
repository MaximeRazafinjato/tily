using Tily.Core.Settings;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    public async Task<SyncRotationModel> RotateAsync(SettingsModel local, Func<Func<SyncCategory, byte[]?>, Task<SyncRotationModel>> rotate, CancellationToken token)
    {
        var departure = await AdoptDepartureAsync(local, token);
        var remoteSession = (await engine.VersionsAsync(token)).Categories.GetValueOrDefault(SyncCategory.Session);
        var rotation = await RotateWithAsync(local, remoteSession, rotate, token);
        return departure.Count == 0 ? rotation : rotation with { Warnings = [.. departure, .. rotation.Warnings] };
    }

    private async Task<IReadOnlyList<string>> AdoptDepartureAsync(SettingsModel local, CancellationToken token)
    {
        if (await engine.DepartureVersionsAsync(token) is not { } versions)
        {
            return [];
        }

        var adoption = await RotateWithAsync(local, versions.Categories.GetValueOrDefault(SyncCategory.Session), export => engine.AdoptDepartureAsync(export, token), token);
        return adoption.Warnings;
    }

    private async Task<SyncRotationModel> RotateWithAsync(
        SettingsModel local,
        SyncRemoteVersionModel? remoteSession,
        Func<Func<SyncCategory, byte[]?>, Task<SyncRotationModel>> rotate,
        CancellationToken token)
    {
        var exportedSessionVersion = (remoteSession?.Version ?? 0) + 1;
        var sessionExported = false;
        bool? followsRemoteSession = null;
        var rotation = await rotate(category =>
        {
            if (SyncCategories.DependsOnSession(category) && !sessionExported && !(followsRemoteSession ??= FollowsRemoteSession(local, remoteSession)))
            {
                return null;
            }

            var export = LocalExport(category, local, exportedSessionVersion);
            sessionExported |= category == SyncCategory.Session && export is not null;
            return export;
        });
        if (engine.GenesisHash() is null)
        {
            return rotation;
        }

        var registry = await engine.RefreshRegistryAsync(token);
        if (registry.ThisDeviceRemoved)
        {
            return rotation;
        }

        var sync = AdoptGenesis(registry);
        var deviceId = registry.Devices.First(device => device.Current).Id;
        var exports = ReadExports(local, sync, sync.Categories.Included(), null);
        var accepted = new Dictionary<SyncCategory, SyncAcceptedModel>();
        foreach (var rotated in rotation.Categories)
        {
            if (AcceptedAfterRotation(rotated, sync.AcceptedFor(rotated.Category), exports, deviceId, time.GetUtcNow()) is { } next)
            {
                accepted[rotated.Category] = next;
            }
        }

        if (rotation.Categories.FirstOrDefault(rotated => rotated.Category == SyncCategory.Session) is { } session)
        {
            var sessionTracked = accepted.ContainsKey(SyncCategory.Session);
            if (sessionTracked)
            {
                KeepStructure(session, sync.AcceptedFor(SyncCategory.Session), exports.Structure);
            }

            foreach (var dependent in rotation.Categories.Where(rotated => SyncCategories.DependsOnSession(rotated.Category)))
            {
                await ReattachAsync(dependent, session, sessionTracked, exportedSessionVersion, exports, accepted, deviceId, token);
            }
        }

        Update(current => accepted.Aggregate(current, (model, entry) => model.WithAccepted(entry.Key, entry.Value)));
        return rotation;
    }

    public async Task<IReadOnlyList<SyncUploadModel>> RepublishAsync(SettingsModel local, CancellationToken token)
    {
        var sync = Settings();
        var versions = SyncCategories.All.ToDictionary(category => category, category => sync.AcceptedFor(category)?.Version ?? 0);
        var sessionVersion = versions[SyncCategory.Session] + 1;
        var uploads = await engine.RepublishAsync(category => LocalExport(category, local, sessionVersion), versions, token);
        var registry = await engine.RefreshRegistryAsync(token);
        var current = AdoptGenesis(registry);
        var deviceId = registry.Devices.First(device => device.Current).Id;
        var exports = ReadExports(local, current, current.Categories.Included(), null);
        var now = time.GetUtcNow();
        var published = uploads
            .Where(upload => exports.Fingerprint(upload.Category) is not null)
            .ToDictionary(upload => upload.Category, upload => new SyncAcceptedModel(upload.Version, exports.Fingerprint(upload.Category)!, upload.Blob, deviceId, now));
        Update(model => published.Aggregate(model, (updated, entry) => updated.WithAccepted(entry.Key, entry.Value)));
        if (published.ContainsKey(SyncCategory.Session))
        {
            _structure.Save(sessionVersion, exports.Structure);
            _structure.Carry(published.Keys.Where(SyncCategories.DependsOnSession), sessionVersion);
        }

        return uploads;
    }

    private bool FollowsRemoteSession(SettingsModel local, SyncRemoteVersionModel? remoteSession)
    {
        var sync = Settings();
        return remoteSession is not null
            && sync.AcceptedFor(SyncCategory.Session) is { } accepted
            && string.Equals(accepted.Blob, remoteSession.Blob, StringComparison.Ordinal)
            && IsStructureKept(accepted, ReadExports(local, sync, [SyncCategory.Session], null));
    }

    private static SyncAcceptedModel? AcceptedAfterRotation(SyncRotatedCategoryModel rotated, SyncAcceptedModel? accepted, SyncLocalExports exports, string deviceId, DateTimeOffset now)
    {
        if (rotated.FromLocalExport)
        {
            return exports.Fingerprint(rotated.Category) is { } fingerprint
                ? new SyncAcceptedModel(rotated.Version, fingerprint, rotated.Blob, deviceId, now)
                : null;
        }

        return accepted is not null && string.Equals(accepted.Blob, rotated.PreviousBlob, StringComparison.Ordinal)
            ? accepted with { Version = rotated.Version, Blob = rotated.Blob, Emitter = deviceId, At = now }
            : null;
    }

    private void KeepStructure(SyncRotatedCategoryModel session, SyncAcceptedModel? previous, string? exportedStructure)
    {
        if (session.FromLocalExport)
        {
            _structure.Save(session.Version, exportedStructure);
            return;
        }

        if (_structure.Load() is { } structure && structure.SessionVersion == previous?.Version)
        {
            _structure.Save(session.Version, structure.Structure);
        }
    }

    private async Task ReattachAsync(
        SyncRotatedCategoryModel dependent,
        SyncRotatedCategoryModel session,
        bool sessionTracked,
        long exportedSessionVersion,
        SyncLocalExports exports,
        Dictionary<SyncCategory, SyncAcceptedModel> accepted,
        string deviceId,
        CancellationToken token)
    {
        var fromLocal = session.FromLocalExport || dependent.FromLocalExport;
        var tracked = accepted.GetValueOrDefault(dependent.Category);
        if (dependent.FromLocalExport && exportedSessionVersion == session.Version)
        {
            if (sessionTracked && tracked is not null)
            {
                _structure.Carry([dependent.Category], session.Version);
            }

            return;
        }

        if (dependent.Version >= SyncAcceptedModel.MaxVersion || (fromLocal && (!sessionTracked || tracked is null)))
        {
            return;
        }

        SyncUploadModel? upload;
        try
        {
            upload = fromLocal
                ? await LocalReattachedAsync(dependent, session.Version, exports, tracked!, token)
                : await RemoteReattachedAsync(dependent, session.Version, token);
        }
        catch (SyncException)
        {
            return;
        }

        if (upload is null || upload.Conflict || tracked is null)
        {
            return;
        }

        accepted[dependent.Category] = new SyncAcceptedModel(upload.Version, tracked.Fingerprint, upload.Blob, deviceId, time.GetUtcNow());
        if (sessionTracked)
        {
            _structure.Carry([dependent.Category], session.Version);
        }
    }

    private async Task<SyncUploadModel?> LocalReattachedAsync(SyncRotatedCategoryModel dependent, long sessionVersion, SyncLocalExports exports, SyncAcceptedModel accepted, CancellationToken token) =>
        string.Equals(exports.Fingerprint(dependent.Category), accepted.Fingerprint, StringComparison.Ordinal) && exports.Payload(dependent.Category, sessionVersion) is { } payload
            ? await engine.UploadAsync(dependent.Category, payload, dependent.Version + 1, token)
            : null;

    private async Task<SyncUploadModel?> RemoteReattachedAsync(SyncRotatedCategoryModel dependent, long sessionVersion, CancellationToken token)
    {
        var resealed = await engine.DownloadAsync(dependent.Category, null, dependent.Version, token);
        if (resealed is null || !string.Equals(resealed.Blob, dependent.Blob, StringComparison.Ordinal)
            || SyncDependentPayloads.Reattached(dependent.Category, resealed.Payload, sessionVersion - 1, sessionVersion) is not { } payload)
        {
            return null;
        }

        return await engine.UploadAsync(dependent.Category, payload, dependent.Version + 1, token);
    }
}
