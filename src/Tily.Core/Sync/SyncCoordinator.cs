using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator(string dataDirectory, SyncEngine engine, SyncSettingsRepository settings, SyncBackupStore backups, TimeProvider time)
{
    private readonly Lock _settingsLock = new();
    private readonly SyncStructureStore _structure = new(dataDirectory);
    private readonly SyncRescueMarker _marker = new(dataDirectory);

    public Func<SettingsModel, IReadOnlyList<string>, SyncPathContextModel> PathContext { get; init; } = SyncPathContextModel.ForThisPc;

    public SyncSettingsModel Settings()
    {
        lock (_settingsLock)
        {
            return LoadSettings();
        }
    }

    public IReadOnlyDictionary<SyncCategory, string> LocalFingerprints(SettingsModel local, SessionModel? session)
    {
        var sync = Settings();
        var included = sync.Categories.Included();
        var exports = ReadExports(local, sync, included, session);
        return included
            .Select(category => (Category: category, Fingerprint: exports.Fingerprint(category)))
            .Where(entry => entry.Fingerprint is not null)
            .ToDictionary(entry => entry.Category, entry => entry.Fingerprint!);
    }

    public string? StructureFingerprint(SessionModel session) => SyncLocalExports.StructureOf(session);

    public SessionModel? ReadSession() => SyncLocalExports.ReadSession(dataDirectory);

    public byte[]? LocalExport(SyncCategory category, SettingsModel local, long? publishedSessionVersion = null)
    {
        var sync = Settings();
        if (!sync.Categories.Includes(category))
        {
            return null;
        }

        var exports = ReadExports(local, sync, sync.Categories.Included(), null);
        return exports.Payload(category, publishedSessionVersion ?? (sync.AcceptedFor(SyncCategory.Session)?.Version ?? 0) + 1);
    }

    private SyncLocalExports ReadExports(SettingsModel local, SyncSettingsModel sync, IReadOnlyCollection<SyncCategory> categories, SessionModel? session) =>
        SyncLocalExports.Read(dataDirectory, PathContext(local, sync.ApprovedFolders), categories, session, local.Persistence.MaxTextBytes);

    private SyncSettingsModel AdoptGenesis(SyncRegistryUpdateModel registry)
    {
        var previous = Settings().Genesis;
        var adopted = Update(current => current.WithGenesis(registry.Genesis));
        if (!string.Equals(previous, adopted.Genesis, StringComparison.Ordinal))
        {
            _structure.Delete();
        }

        return adopted;
    }

    private SyncSettingsModel Update(Func<SyncSettingsModel, SyncSettingsModel> change)
    {
        lock (_settingsLock)
        {
            var current = LoadSettings();
            var updated = change(current);
            if (!ReferenceEquals(updated, current))
            {
                settings.Save(updated);
            }

            return updated;
        }
    }

    private SyncSettingsModel LoadSettings()
    {
        var loaded = settings.Load();
        return loaded with
        {
            AcceptedUrls = loaded.AcceptedUrls.Where(IsSafeUrl).ToList(),
            PendingUrls = loaded.PendingUrls.Where(pair => IsSafeUrl(pair.Value)).ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase),
            ApprovedFolders = loaded.ApprovedFolders.Where(SyncPathPolicy.IsLexicallySafe).ToList()
        };
    }

    private static bool IsSafeUrl(string url) => SyncUrlPolicy.Reduce(url) is not null;

    private SyncAcceptedModel AcceptedOf(SyncReceivedVersionModel received, string fingerprint) =>
        new(received.Version, fingerprint, received.Blob, received.Emitter, time.GetUtcNow());
}
