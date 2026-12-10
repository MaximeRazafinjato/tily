using System.Text.Json;
using Tily.Core.Agents;
using Tily.Core.Git;
using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.Shortcuts;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

internal sealed class SyncLocalExports
{
    private static readonly SyncPathContextModel NeutralPaths = new(@"C:\", [], [], [], _ => false, _ => false);

    private SyncLocalExports(
        SyncPreferencesPayloadModel? preferences,
        SyncShortcutsPayloadModel? shortcuts,
        SessionModel? session,
        SyncSessionExportModel? sessionExport,
        string? sessionError)
    {
        Preferences = preferences;
        Shortcuts = shortcuts;
        Session = session;
        SessionExport = sessionExport;
        SessionError = sessionError;
    }

    public SyncPreferencesPayloadModel? Preferences { get; }

    public SyncShortcutsPayloadModel? Shortcuts { get; }

    public SessionModel? Session { get; }

    public SyncSessionExportModel? SessionExport { get; }

    public string? SessionError { get; }

    public string? Structure => SessionExport is null ? null : StructureOf(Session);

    public static SyncLocalExports Read(
        string dataDirectory,
        SyncPathContextModel paths,
        IReadOnlyCollection<SyncCategory> categories,
        SessionModel? session,
        long maxTextBytes)
    {
        var preferences = categories.Contains(SyncCategory.Preferences)
            ? SyncPreferencesCodec.Export(
                new AppearanceSettingsRepository(dataDirectory).Load(),
                new NotificationSettingsRepository(dataDirectory).Load(),
                new GitSettingsRepository(dataDirectory).Load())
            : null;
        var shortcuts = categories.Contains(SyncCategory.Shortcuts)
            ? SyncShortcutsCodec.Export(new ShortcutSettingsRepository(dataDirectory).Load())
            : null;
        if (!categories.Contains(SyncCategory.Session))
        {
            return new SyncLocalExports(preferences, shortcuts, null, null, null);
        }

        var local = session ?? ReadSession(dataDirectory);
        if (local is null)
        {
            return new SyncLocalExports(preferences, shortcuts, null, null, SyncCoordinatorMessages.LocalSessionUnreadable);
        }

        var text = categories.Contains(SyncCategory.Text)
            ? new PaneTextRepository(dataDirectory, maxTextBytes).Load().Text
            : new Dictionary<string, string>();
        try
        {
            var context = new SyncExportContextModel(paths, categories.Contains(SyncCategory.Addresses), text, 0);
            return new SyncLocalExports(preferences, shortcuts, local, SyncSessionCodec.Export(local, context), null);
        }
        catch (SyncException exception)
        {
            return new SyncLocalExports(preferences, shortcuts, local, null, exception.Message);
        }
    }

    public static SessionModel? ReadSession(string dataDirectory)
    {
        var path = Path.Combine(dataDirectory, SyncBackupStore.SessionFileName);
        try
        {
            var session = File.Exists(path) ? JsonSerializer.Deserialize<SessionModel>(File.ReadAllText(path), SessionRepository.JsonOptions) : null;
            return session is not null && SessionValidator.Validate(session).IsValid ? session : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public static string? StructureOf(SessionModel? session)
    {
        if (session is null)
        {
            return null;
        }

        try
        {
            var export = SyncSessionCodec.Export(session, new SyncExportContextModel(NeutralPaths, false, new Dictionary<string, string>(), 0));
            return SyncSessionCodec.StructureFingerprint(export.Session);
        }
        catch (SyncException)
        {
            return null;
        }
    }

    public byte[]? Payload(SyncCategory category, long sessionVersion) => category switch
    {
        SyncCategory.Preferences => Preferences is null ? null : SyncJson.Write(Preferences),
        SyncCategory.Shortcuts => Shortcuts is null ? null : SyncJson.Write(Shortcuts),
        SyncCategory.Session => SessionExport is null ? null : SyncJson.Write(SessionExport.Session),
        SyncCategory.Addresses => SessionExport is null ? null : SyncJson.Write(SessionExport.Addresses with { SessionVersion = sessionVersion }),
        SyncCategory.Notes => SessionExport is null ? null : SyncJson.Write(SessionExport.Notes with { SessionVersion = sessionVersion }),
        SyncCategory.Text => SessionExport is null ? null : SyncJson.Write(SessionExport.Text with { SessionVersion = sessionVersion }),
        _ => null
    };

    public string? Fingerprint(SyncCategory category) => Payload(category, 0) is { } payload ? SyncHex.Hash(payload) : null;

    public static string FingerprintOf<T>(T payload) => SyncHex.Hash(SyncJson.Write(payload));
}
