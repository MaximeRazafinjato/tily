using Tily.Core.Agents;
using Tily.Core.Git;
using Tily.Core.Session;
using Tily.Core.Settings;

namespace Tily.Core.Sync.Content;

public static class SyncPreferencesCodec
{
    public const string InvalidMessage = "Préférences reçues invalides : refusées.";

    public static SyncPreferencesPayloadModel Export(AppearanceSettingsModel appearance, NotificationSettingsModel notifications, GitSettingsModel git)
    {
        var normalizedAppearance = appearance.Normalized();
        var normalizedNotifications = notifications.Normalized();
        return new SyncPreferencesPayloadModel
        {
            Format = SyncJson.CurrentFormat,
            Appearance = AppearancePayloadOf(normalizedAppearance),
            Notifications = new SyncNotificationsPayloadModel
            {
                WindowsToast = normalizedNotifications.WindowsToast,
                Sound = SharedSoundOf(normalizedNotifications.Sound),
                TaskbarFlash = normalizedNotifications.TaskbarFlash,
                NotifyDone = normalizedNotifications.NotifyDone,
                DoneSound = SharedSoundOf(normalizedNotifications.DoneSound)
            },
            Git = new SyncGitPayloadModel { AutoFetch = git.AutoFetch }
        };
    }

    public static void Validate(SyncPreferencesPayloadModel received) =>
        Resolve(received, AppearanceSettingsModel.Default, NotificationSettingsModel.Default);

    public static SyncPreferencesResultModel Apply(SyncPreferencesPayloadModel received, string dataDirectory)
    {
        Validate(received);
        var appearanceRepository = new AppearanceSettingsRepository(dataDirectory);
        var notificationRepository = new NotificationSettingsRepository(dataDirectory);
        var gitRepository = new GitSettingsRepository(dataDirectory);
        var localAppearance = appearanceRepository.Load();
        var localNotifications = notificationRepository.Load();
        var localGit = gitRepository.Load();
        var resolved = Resolve(received, localAppearance, localNotifications);

        var appearanceChanged = resolved.Appearance != localAppearance;
        var notificationsChanged = resolved.Notifications != localNotifications;
        var gitChanged = resolved.Git != localGit;
        if (appearanceChanged)
        {
            appearanceRepository.Save(resolved.Appearance);
        }

        if (notificationsChanged)
        {
            notificationRepository.Save(resolved.Notifications);
        }

        if (gitChanged)
        {
            gitRepository.Save(resolved.Git);
        }

        return new SyncPreferencesResultModel(Export(resolved.Appearance, resolved.Notifications, resolved.Git), appearanceChanged, notificationsChanged, gitChanged);
    }

    private static ResolvedPreferences Resolve(SyncPreferencesPayloadModel received, AppearanceSettingsModel localAppearance, NotificationSettingsModel localNotifications)
    {
        if (received.Format != SyncJson.CurrentFormat
            || !IsSharedSound(received.Notifications.Sound)
            || !IsSharedSound(received.Notifications.DoneSound)
            || HasHiddenCharacters(received.Appearance.Ambiance))
        {
            throw new SyncException(InvalidMessage);
        }

        var ambiance = SyncAmbianceConverter.ToLocal(received.Appearance.Ambiance, localAppearance.Ambiance.Background) ?? throw new SyncException(InvalidMessage);
        var appearance = (localAppearance with
        {
            FontSize = received.Appearance.FontSize,
            Accent = received.Appearance.Accent,
            Ambiance = ambiance
        }).Normalized();
        var reconverted = received with { Appearance = AppearancePayloadOf(appearance) };
        if (!SyncJson.Write(received).AsSpan().SequenceEqual(SyncJson.Write(reconverted)))
        {
            throw new SyncException(InvalidMessage);
        }

        var notifications = localNotifications with
        {
            WindowsToast = received.Notifications.WindowsToast,
            Sound = received.Notifications.Sound ?? localNotifications.Sound,
            TaskbarFlash = received.Notifications.TaskbarFlash,
            NotifyDone = received.Notifications.NotifyDone,
            DoneSound = received.Notifications.DoneSound ?? localNotifications.DoneSound
        };
        return new ResolvedPreferences(appearance, notifications, new GitSettingsModel(received.Git.AutoFetch));
    }

    private static SyncAppearancePayloadModel AppearancePayloadOf(AppearanceSettingsModel appearance) => new()
    {
        FontSize = appearance.FontSize,
        Accent = appearance.Accent,
        Ambiance = SyncAmbianceConverter.ToPayload(appearance.Ambiance)
    };

    private static string? SharedSoundOf(string sound) => NotificationSettingsModel.Sounds.Contains(sound, StringComparer.Ordinal) ? sound : null;

    private static bool IsSharedSound(string? sound) => sound is null || NotificationSettingsModel.Sounds.Contains(sound, StringComparer.Ordinal);

    private static bool HasHiddenCharacters(SyncAmbianceModel ambiance) =>
        ambiance.Presets.Any(preset => !IsVisible(preset.Name)) || (ambiance.Terminal.FontFamily is { } fontFamily && !IsVisible(fontFamily));

    private static bool IsVisible(string text) => SessionNames.Allowed(text).Length == text.Length;

    private sealed record ResolvedPreferences(AppearanceSettingsModel Appearance, NotificationSettingsModel Notifications, GitSettingsModel Git);
}
