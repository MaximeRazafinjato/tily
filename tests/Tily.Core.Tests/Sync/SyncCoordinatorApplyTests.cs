using Tily.Core.Agents;
using Tily.Core.Context;
using Tily.Core.Git;
using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.Shell;
using Tily.Core.Shortcuts;
using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Tily.Core.Tests.Sync.Content;
using Tily.Core.Updates;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorApplyTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task Apply_WhenFullReception_ThenShellsEditorAndUpdatesUnchangedByteForByte()
    {
        var (desktop, laptop) = await _network.PairAsync();
        Customize(desktop);
        await desktop.SendAsync();
        var untouched = new[] { ShellPathsRepository.FileName, EditorSettingsRepository.FileName, UpdateSettingsRepository.FileName };
        var before = laptop.Hashes(untouched.Contains);

        await laptop.ReceiveAsync();

        Assert.Equal(before, laptop.Hashes(untouched.Contains));
    }

    [Fact]
    public async Task Apply_WhenPreferencesReceived_ThenAppearanceWrittenAndOtherFilesKept()
    {
        var (desktop, laptop) = await _network.PairAsync(SyncCategoriesModel.Default with { Shortcuts = false, Session = false });
        Customize(desktop);
        await desktop.SendAsync();
        var kept = new[] { ShortcutSettingsRepository.FileName, SyncBackupStore.SessionFileName };
        var before = laptop.Hashes(kept.Contains);

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 1);

        Assert.Equal(before, laptop.Hashes(kept.Contains));
        Assert.Equal((true, 18, 1), (application.SettingsChanged, new AppearanceSettingsRepository(laptop.Directory).Load().FontSize, laptop.Backups.List().Count));
    }

    [Fact]
    public async Task Apply_WhenSessionReceived_ThenBackupAndRescueMarkerWritten()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 7);

        var marker = new SyncRescueMarker(laptop.Directory).Read()!;
        Assert.Equal((7L, application.Backup, SyncRescuePhase.Sent), (marker.Request, marker.Backup, marker.Phase));
    }

    [Fact]
    public async Task Apply_WhenWritingSettingsFails_ThenRescueMarkerRemoved()
    {
        var (desktop, laptop) = await _network.PairAsync();
        Customize(desktop);
        await desktop.SendAsync();
        var pending = (await laptop.FetchAsync()).Pending!;

        using (File.Open(Path.Combine(laptop.Directory, AppearanceSettingsRepository.FileName), FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            Assert.ThrowsAny<UnauthorizedAccessException>(() => laptop.Coordinator.Apply(pending, false, 1));
        }

        Assert.Null(new SyncRescueMarker(laptop.Directory).Read());
    }

    [Fact]
    public async Task Apply_WhenNotValidated_ThenReceivedNamesQuarantined()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 1);

        Assert.Equal(application.Session!.Workspaces.Select(workspace => workspace.Id), laptop.Settings.Load().Quarantine.Workspaces);
    }

    [Fact]
    public async Task Apply_WhenValidated_ThenOnlyPaneTextQuarantined()
    {
        var categories = SyncCategoriesModel.Default with { Text = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        desktop.WriteText("local-pane", "sortie du terminal");
        await desktop.SendAsync();

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, true, 1);

        var quarantine = laptop.Settings.Load().Quarantine;
        Assert.Equal((application.Text.Keys.Single(), 1), (quarantine.TextPanes.Single(), quarantine.Count));
    }

    [Fact]
    public async Task Apply_WhenQuarantineWouldOverflow_ThenWholeReceptionRefusedAndNothingWritten()
    {
        var (desktop, laptop) = await _network.PairAsync();
        Customize(desktop);
        await desktop.SendAsync();
        var pending = (await laptop.FetchAsync()).Pending!;
        var full = new SyncQuarantineModel { Workspaces = Enumerable.Range(0, SyncQuarantineModel.MaxIdsPerKind).Select(index => $"recu-{index}").ToList() };
        laptop.Settings.Save(laptop.Settings.Load() with { Quarantine = full });
        var before = laptop.Hashes(path => !path.StartsWith(SyncLocalDirectory.Name, StringComparison.Ordinal));

        Assert.Throws<SyncException>(() => laptop.Coordinator.Apply(pending, false, 1));

        Assert.Equal(before, laptop.Hashes(path => !path.StartsWith(SyncLocalDirectory.Name, StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Apply_WhenPreviewAlreadyApplied_ThenOutdated()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        var pending = (await laptop.FetchAsync()).Pending!;
        laptop.Saved(laptop.Coordinator.Apply(pending, false, 1));

        var exception = Assert.Throws<SyncException>(() => laptop.Coordinator.Apply(pending, false, 2));

        Assert.Equal(SyncCoordinatorMessages.OutdatedPreview, exception.Message);
    }

    [Fact]
    public async Task Apply_WhenLocalStructureChangedSinceAddressPreview_ThenRefused()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Browsing(SyncSessionFixture.Local(), "https://docs.example.com/autre"));
        await desktop.SendAsync();
        var pending = (await laptop.FetchAsync()).Pending!;
        laptop.WriteSession(SyncCoordinatorSendTests.Renamed(laptop.ReadSession(), "Renommé ici"));

        var exception = Assert.Throws<SyncException>(() => laptop.Coordinator.Apply(pending, false, 2));

        Assert.Equal(SyncCoordinatorMessages.LocalSessionChanged, exception.Message);
    }

    [Fact]
    public async Task Apply_WhenAddressesIgnoredForChangedLocalStructureAndPreferencesReceived_ThenSessionLeftAlone()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Browsing(SyncSessionFixture.Local(), "https://docs.example.com/autre"));
        var appearance = new AppearanceSettingsRepository(desktop.Directory);
        appearance.Save(appearance.Load() with { FontSize = 18 });
        await desktop.SendAsync();
        laptop.WriteSession(SyncCoordinatorSendTests.Renamed(laptop.ReadSession(), "Renommé ici"));
        new SyncRescueMarker(laptop.Directory).Delete();
        var structure = Path.Combine(SyncLocalDirectory.Name, "structure.json");
        var before = laptop.Hashes(structure.Equals);

        var pending = (await laptop.FetchAsync()).Pending!;
        var application = laptop.Coordinator.Apply(pending, false, 2);

        Assert.Equal(
            (null, "Preferences", null, null, before[structure]),
            (pending.Session, string.Join(",", pending.Received.Keys), application.Session, new SyncRescueMarker(laptop.Directory).Read(), laptop.Hashes(structure.Equals)[structure]));
    }

    [Fact]
    public async Task SessionApplied_WhenAppliedSessionSaved_ThenNoAutomaticEcho()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true, Notes = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        Customize(desktop);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();

        var result = await laptop.SendAsync(automatic: true);

        Assert.Equal((0, 0), (result.Sent.Count, result.Conflicts.Count));
    }

    [Fact]
    public async Task SessionApplied_WhenAppliedSessionSaved_ThenAcceptedVersionsMatchReceived()
    {
        var (desktop, laptop) = await _network.PairAsync();
        var sent = await desktop.SendAsync();
        await laptop.ReceiveAsync();

        var accepted = laptop.Settings.Load();

        Assert.All(sent.Sent, upload => Assert.Equal(upload.Blob, accepted.AcceptedFor(upload.Category)!.Blob));
    }

    [Fact]
    public async Task Restore_WhenBackupHasTextAndSettings_ThenRestoresThem()
    {
        var (_, laptop) = await _network.PairAsync();
        laptop.WriteText("local-pane", "texte d'origine");
        var appearancePath = Path.Combine(laptop.Directory, AppearanceSettingsRepository.FileName);
        var original = File.ReadAllBytes(appearancePath);
        var backup = laptop.Backups.Create("Test", [SyncCategory.Preferences, SyncCategory.Session], SyncQuarantineModel.Empty);
        new AppearanceSettingsRepository(laptop.Directory).Save(new AppearanceSettingsModel(20));

        var application = laptop.Coordinator.Restore(backup.Id);

        Assert.Equal(("texte d'origine", Convert.ToHexString(original), true), (application.Text["local-pane"], Convert.ToHexString(File.ReadAllBytes(appearancePath)), application.SettingsChanged));
    }

    [Fact]
    public async Task Restore_WhenBackupHadQuarantine_ThenMergedBack()
    {
        var (_, laptop) = await _network.PairAsync();
        var backup = laptop.Backups.Create("Test", [SyncCategory.Session], new SyncQuarantineModel { Workspaces = ["local-ws"] });

        laptop.Coordinator.Restore(backup.Id);

        Assert.Equal(["local-ws"], laptop.Settings.Load().Quarantine.Workspaces);
    }

    private static void Customize(SyncCoordinatorTestPc pc)
    {
        var appearance = new AppearanceSettingsRepository(pc.Directory);
        appearance.Save(appearance.Load() with { FontSize = 18 });
        var notifications = new NotificationSettingsRepository(pc.Directory);
        notifications.Save(notifications.Load() with { TaskbarFlash = false });
        new GitSettingsRepository(pc.Directory).Save(new GitSettingsModel(false));
        var shortcuts = new ShortcutSettingsRepository(pc.Directory);
        var changed = shortcuts.Load();
        changed.LeaderTimeoutSeconds = 3;
        shortcuts.Save(changed);
        var session = SyncSessionFixture.Local();
        session.Workspaces[0].Note = "note envoyée";
        pc.WriteSession(session);
    }

    public void Dispose() => _network.Dispose();
}
