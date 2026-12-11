using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncSettingsRepositoryTests : IDisposable
{
    private const string Genesis = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
    private const string OtherGenesis = "fedcba9876543210fedcba9876543210fedcba9876543210fedcba9876543210";
    private const string Hash = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string DeviceId = "0123456789abcdef0123456789abcdef";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Load_WhenNoFile_ThenReturnsDisabledDefaultsAndWritesTemplate()
    {
        var repository = new SyncSettingsRepository(_directory);

        var settings = repository.Load();

        Assert.False(settings.Enabled);
        Assert.Equal(SyncMode.Manual, settings.Mode);
        Assert.Equal(SyncCategoriesModel.Default, settings.Categories);
        Assert.Contains("\"mode\": \"manual\"", File.ReadAllText(repository.FilePath));
    }

    [Fact]
    public void Load_WhenNoFile_ThenChecksPreferencesShortcutsAndSessionOnly()
    {
        var repository = new SyncSettingsRepository(_directory);

        var included = repository.Load().Categories.Included();

        Assert.Equal([SyncCategory.Preferences, SyncCategory.Shortcuts, SyncCategory.Session], included);
    }

    [Fact]
    public void Load_WhenInvalidJson_ThenReturnsDefaultsWithoutRewriting()
    {
        var repository = new SyncSettingsRepository(_directory);
        File.WriteAllText(repository.FilePath, "{ pas du json");

        var settings = repository.Load();

        Assert.False(settings.Enabled);
        Assert.Equal("{ pas du json", File.ReadAllText(repository.FilePath));
    }

    [Fact]
    public void Save_WhenReloaded_ThenKeepsEveryField()
    {
        var repository = new SyncSettingsRepository(_directory);
        var at = new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
        var saved = SyncSettingsModel.Default.WithGenesis(Genesis) with
        {
            Enabled = true,
            Mode = SyncMode.Automatic,
            Categories = SyncCategoriesModel.Default.With(SyncCategory.Text, true),
            DeviceName = "PORTABLE",
            Account = new SyncAccountModel("moi@example.com", "Moi"),
            Minimum = new Dictionary<string, long> { ["session"] = 12 },
            AcceptedUrls = ["https://example.com/docs"],
            ApprovedFolders = [@"D:\Code"],
            Quarantine = new SyncQuarantineModel { Tabs = ["tab-1"] },
            PendingUrls = new Dictionary<string, string> { ["pane-1"] = "https://example.com/docs" },
            DeviceNotices = [new SyncDeviceNoticeModel(DeviceId, "BUREAU", "ABCD-EF01-2345-6789-ABCD-EF01-2345-6789", SyncDeviceNoticeMethod.Passphrase, at)],
            Alerts = [new SyncAlertModel(SyncAlertKind.StaleKey, at)],
            DisconnectReason = SyncDisconnectReason.Revoked
        };
        saved = saved.WithAccepted(SyncCategory.Session, new SyncAcceptedModel(12, Hash, Hash, DeviceId, at));

        repository.Save(saved);
        var loaded = repository.Load();

        Assert.Equal(
            (true, SyncMode.Automatic, true, "PORTABLE", "moi@example.com", Genesis, 12L, 12L, "https://example.com/docs", @"D:\Code", "tab-1", "https://example.com/docs", SyncDeviceNoticeMethod.Passphrase, SyncAlertKind.StaleKey, (SyncDisconnectReason?)SyncDisconnectReason.Revoked),
            (loaded.Enabled, loaded.Mode, loaded.Categories.Text, loaded.DeviceName, loaded.Account?.Email, loaded.Genesis, loaded.AcceptedFor(SyncCategory.Session)?.Version, loaded.MinimumFor(SyncCategory.Session), loaded.AcceptedUrls.Single(), loaded.ApprovedFolders.Single(), loaded.Quarantine.Tabs.Single(), loaded.PendingUrls["pane-1"], loaded.DeviceNotices.Single().Method, loaded.Alerts.Single().Kind, loaded.DisconnectReason));
    }

    [Fact]
    public void Load_WhenUnknownModeAndReason_ThenFallsBackToManualWithoutReason()
    {
        var repository = new SyncSettingsRepository(_directory);
        File.WriteAllText(repository.FilePath, """{ "enabled": true, "mode": "AUTOMATIC", "disconnectReason": "stolen" }""");

        var settings = repository.Load();

        Assert.Equal((true, SyncMode.Manual, (SyncDisconnectReason?)null), (settings.Enabled, settings.Mode, settings.DisconnectReason));
    }

    [Fact]
    public void Load_WhenInvalidIdsAndKeys_ThenFiltersThem()
    {
        var repository = new SyncSettingsRepository(_directory);
        File.WriteAllText(repository.FilePath, $$"""
            {
              "genesis": "{{Genesis}}",
              "accepted": {
                "session": { "version": 3, "fingerprint": "{{Hash}}", "blob": "{{Hash}}", "emitter": "{{DeviceId}}", "at": "2026-12-10T09:00:00Z" },
                "shells": { "version": 3, "fingerprint": "{{Hash}}", "blob": "{{Hash}}", "emitter": "{{DeviceId}}", "at": "2026-12-10T09:00:00Z" },
                "notes": { "version": 0, "fingerprint": "{{Hash}}", "blob": "{{Hash}}", "emitter": "{{DeviceId}}", "at": "2026-12-10T09:00:00Z" },
                "text": { "version": 3, "fingerprint": "court", "blob": "{{Hash}}", "emitter": "{{DeviceId}}", "at": "2026-12-10T09:00:00Z" }
              },
              "minimum": { "session": 4, "Session": 5, "text": 9007199254740992 },
              "quarantine": { "workspaces": ["ok-1", "..\\x", "a:b", null, "OK-1"], "tabs": ["tab\u0000"] },
              "pendingUrls": { "pane-1": "https://example.com", "..\\pane": "https://example.com", "pane-2": "" }
            }
            """);

        var settings = repository.Load();

        Assert.Equal(
            (1, 1, 1, 0, 1),
            (settings.Accepted.Count, settings.Minimum.Count, settings.Quarantine.Workspaces.Count, settings.Quarantine.Tabs.Count, settings.PendingUrls.Count));
    }

    [Fact]
    public void Load_WhenListsTooLong_ThenKeepsMostRecentWithinBounds()
    {
        var repository = new SyncSettingsRepository(_directory);
        var urls = Enumerable.Range(0, SyncSettingsModel.MaxAcceptedUrls + 20).Select(index => $"https://example.com/{index}").ToList();
        var folders = Enumerable.Range(0, SyncSettingsModel.MaxApprovedFolders + 5).Select(index => $@"D:\Code\{index}").ToList();
        var pending = Enumerable.Range(0, SyncSettingsModel.MaxPendingUrls + 3).ToDictionary(index => $"pane-{index}", index => $"https://example.com/{index}");
        var alerts = Enumerable.Range(0, SyncSettingsModel.MaxAlerts + 4).Select(index => new SyncAlertModel(SyncAlertKind.Diverged, DateTimeOffset.UnixEpoch.AddDays(index))).ToList();

        repository.Save(SyncSettingsModel.Default with { AcceptedUrls = urls, ApprovedFolders = folders, PendingUrls = pending, Alerts = alerts });
        var settings = repository.Load();

        Assert.Equal(
            (SyncSettingsModel.MaxAcceptedUrls, urls[^1], SyncSettingsModel.MaxApprovedFolders, SyncSettingsModel.MaxPendingUrls, SyncSettingsModel.MaxAlerts),
            (settings.AcceptedUrls.Count, settings.AcceptedUrls[^1], settings.ApprovedFolders.Count, settings.PendingUrls.Count, settings.Alerts.Count));
    }

    [Fact]
    public void Load_WhenDeviceNameHasControlAndBidiCharacters_ThenCleansAndBoundsIt()
    {
        var repository = new SyncSettingsRepository(_directory);
        File.WriteAllText(repository.FilePath, "{ \"deviceName\": \"PC\\u202E-\\u200BBUREAU\\n" + new string('x', 80) + "\" }");

        var settings = repository.Load();

        Assert.Equal(("PC-BUREAU" + new string('x', SyncSettingsModel.MaxDeviceNameLength - 9)), settings.DeviceName);
    }

    [Fact]
    public void Load_WhenDeviceNameEmpty_ThenFallsBackToAName()
    {
        var repository = new SyncSettingsRepository(_directory);
        File.WriteAllText(repository.FilePath, """{ "deviceName": "\u200B" }""");

        var settings = repository.Load();

        Assert.False(string.IsNullOrWhiteSpace(settings.DeviceName));
    }

    [Fact]
    public void Load_WhenGenesisMissing_ThenForgetsAcceptedVersions()
    {
        var repository = new SyncSettingsRepository(_directory);
        File.WriteAllText(repository.FilePath, $$"""
            { "accepted": { "session": { "version": 3, "fingerprint": "{{Hash}}", "blob": "{{Hash}}", "emitter": "{{DeviceId}}", "at": "2026-12-10T09:00:00Z" } }, "minimum": { "session": 3 } }
            """);

        var settings = repository.Load();

        Assert.Equal((0, 0), (settings.Accepted.Count, settings.Minimum.Count));
    }

    [Fact]
    public void WithGenesis_WhenDifferentGenesis_ThenClearsAcceptedMinimumAndNotices()
    {
        var at = DateTimeOffset.UnixEpoch;
        var settings = SyncSettingsModel.Default.WithGenesis(Genesis)
            .WithAccepted(SyncCategory.Preferences, new SyncAcceptedModel(2, Hash, Hash, DeviceId, at)) with
        {
            Minimum = new Dictionary<string, long> { ["preferences"] = 2 },
            DeviceNotices = [new SyncDeviceNoticeModel(DeviceId, "BUREAU", "ABCD-EF01-2345-6789-ABCD-EF01-2345-6789", SyncDeviceNoticeMethod.Code, at)]
        };

        var reset = settings.WithGenesis(OtherGenesis);

        Assert.Equal((OtherGenesis, 0, 0, 0), (reset.Genesis, reset.Accepted.Count, reset.Minimum.Count, reset.DeviceNotices.Count));
    }

    [Fact]
    public void WithGenesis_WhenSameGenesis_ThenKeepsAcceptedVersions()
    {
        var settings = SyncSettingsModel.Default.WithGenesis(Genesis)
            .WithAccepted(SyncCategory.Preferences, new SyncAcceptedModel(2, Hash, Hash, DeviceId, DateTimeOffset.UnixEpoch));

        var kept = settings.WithGenesis(Genesis);

        Assert.Equal(2, kept.AcceptedFor(SyncCategory.Preferences)?.Version);
    }

    [Fact]
    public void WithAccepted_WhenNoGenesis_ThenThrowsInsteadOfLosingIt()
    {
        var settings = SyncSettingsModel.Default;

        var exception = Assert.Throws<InvalidOperationException>(() => settings.WithAccepted(SyncCategory.Session, new SyncAcceptedModel(3, Hash, Hash, DeviceId, DateTimeOffset.UnixEpoch)));

        Assert.Equal("Version acceptée sans registre de synchronisation vérifié.", exception.Message);
    }

    [Fact]
    public void Save_WhenMinimumWithoutGenesis_ThenRefusesAndWritesNothing()
    {
        var repository = new SyncSettingsRepository(_directory);
        var settings = SyncSettingsModel.Default with { Minimum = new Dictionary<string, long> { ["session"] = 12 } };

        var exception = Assert.Throws<InvalidOperationException>(() => repository.Save(settings));

        Assert.Equal(("Version acceptée sans registre de synchronisation vérifié.", false), (exception.Message, File.Exists(repository.FilePath)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
