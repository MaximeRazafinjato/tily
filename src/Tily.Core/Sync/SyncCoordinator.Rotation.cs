using Tily.Core.Settings;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    public async Task<SyncRotationModel> RotateAsync(SettingsModel local, Func<Func<SyncCategory, byte[]?>, Task<SyncRotationModel>> rotate, CancellationToken token)
    {
        var remoteSession = (await engine.VersionsAsync(token)).Categories.GetValueOrDefault(SyncCategory.Session);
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

        var session = rotation.Categories.FirstOrDefault(rotated => rotated.Category == SyncCategory.Session);
        if (session is not null && accepted.ContainsKey(SyncCategory.Session))
        {
            KeepStructure(session, sync.AcceptedFor(SyncCategory.Session), exports.Structure);
            foreach (var dependent in rotation.Categories.Where(rotated => SyncCategories.DependsOnSession(rotated.Category) && accepted.ContainsKey(rotated.Category)))
            {
                if (dependent.FromLocalExport && exportedSessionVersion == session.Version)
                {
                    _structure.Carry([dependent.Category], session.Version);
                    continue;
                }

                if (await ReattachedAsync(dependent, session.Version, exports, accepted[dependent.Category], deviceId, token) is { } reattached)
                {
                    accepted[dependent.Category] = reattached;
                    _structure.Carry([dependent.Category], session.Version);
                }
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

    private async Task<SyncAcceptedModel?> ReattachedAsync(
        SyncRotatedCategoryModel dependent,
        long sessionVersion,
        SyncLocalExports exports,
        SyncAcceptedModel accepted,
        string deviceId,
        CancellationToken token)
    {
        if (!string.Equals(exports.Fingerprint(dependent.Category), accepted.Fingerprint, StringComparison.Ordinal)
            || exports.Payload(dependent.Category, sessionVersion) is not { } payload
            || dependent.Version >= SyncAcceptedModel.MaxVersion)
        {
            return null;
        }

        var upload = await engine.UploadAsync(dependent.Category, payload, dependent.Version + 1, token);
        return upload.Conflict ? null : new SyncAcceptedModel(upload.Version, accepted.Fingerprint, upload.Blob, deviceId, time.GetUtcNow());
    }
}
