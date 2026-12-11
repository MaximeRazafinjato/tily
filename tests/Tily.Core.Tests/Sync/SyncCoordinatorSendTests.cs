using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.Shortcuts;
using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Tily.Core.Tests.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorSendTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task SendAsync_WhenFirstSend_ThenCheckedCategoriesSent()
    {
        var (desktop, _) = await _network.PairAsync();

        var result = await desktop.SendAsync();

        Assert.Equal([SyncCategory.Preferences, SyncCategory.Shortcuts, SyncCategory.Session], result.Sent.Select(upload => upload.Category));
    }

    [Fact]
    public async Task SendAsync_WhenCategoryUnchecked_ThenNotSent()
    {
        var (desktop, _) = await _network.PairAsync(SyncCategoriesModel.Default with { Shortcuts = false });

        var result = await desktop.SendAsync();

        Assert.DoesNotContain(SyncCategory.Shortcuts, result.Sent.Select(upload => upload.Category));
    }

    [Fact]
    public async Task SendAsync_WhenNothingChangedSinceLastSend_ThenNothingSent()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();

        var result = await desktop.SendAsync();

        Assert.Empty(result.Sent);
    }

    [Fact]
    public async Task SendAsync_WhenSessionSent_ThenAcceptedVersionAndEmitterRecorded()
    {
        var (desktop, _) = await _network.PairAsync();

        var result = await desktop.SendAsync();

        var accepted = desktop.Settings.Load().AcceptedFor(SyncCategory.Session)!;
        Assert.Equal((1L, desktop.Pc.Id, result.Sent.Single(upload => upload.Category == SyncCategory.Session).Blob), (accepted.Version, accepted.Emitter, accepted.Blob));
    }

    [Fact]
    public async Task SendAsync_WhenSessionChanges_ThenAddressesSentAlongWithNewSessionVersion()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(Renamed(SyncSessionFixture.Local(), "Client B"));

        var result = await desktop.SendAsync();

        Assert.Equal([SyncCategory.Session, SyncCategory.Addresses], result.Sent.Select(upload => upload.Category));
    }

    [Fact]
    public async Task SendAsync_WhenOnlyAddressChanges_ThenAddressesSentAlone()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, _) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        desktop.WriteSession(Browsing(SyncSessionFixture.Local(), "https://docs.example.com/autre"));

        var result = await desktop.SendAsync();

        Assert.Equal([SyncCategory.Addresses], result.Sent.Select(upload => upload.Category));
    }

    [Fact]
    public async Task SendAsync_WhenAutomatic_ThenPaneTextNeverSent()
    {
        var categories = SyncCategoriesModel.Default with { Text = true };
        var (desktop, _) = await _network.PairAsync(categories);
        desktop.WriteText("local-pane", "sortie du terminal");

        var result = await desktop.SendAsync(automatic: true);

        Assert.DoesNotContain(SyncCategory.Text, result.Sent.Select(upload => upload.Category));
    }

    [Fact]
    public async Task SendAsync_WhenTextUnchangedSinceAutomaticSessionSend_ThenResentForNewSessionVersion()
    {
        var categories = SyncCategoriesModel.Default with { Text = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        desktop.WriteText("local-pane", "sortie du terminal");
        await desktop.SendAsync();
        desktop.WriteSession(Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync(automatic: true);

        var result = await desktop.SendAsync();

        var fetched = await laptop.FetchAsync();
        Assert.Equal(("Text", true), (string.Join(",", result.Sent.Select(upload => upload.Category)), fetched.Pending!.Received.ContainsKey(SyncCategory.Text)));
    }

    [Fact]
    public async Task SendAsync_WhenTextSentWithCurrentSessionVersion_ThenNotResent()
    {
        var categories = SyncCategoriesModel.Default with { Text = true };
        var (desktop, _) = await _network.PairAsync(categories);
        desktop.WriteText("local-pane", "sortie du terminal");
        await desktop.SendAsync();
        desktop.WriteSession(Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();

        var result = await desktop.SendAsync();

        Assert.Empty(result.Sent);
    }

    [Fact]
    public async Task SendAsync_WhenBothPcsChangedSession_ThenConflictAndNothingSent()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();
        laptop.WriteSession(Renamed(laptop.ReadSession(), "Client C"));

        var result = await laptop.SendAsync();

        Assert.Equal(("Session", 0), (string.Join(",", result.Conflicts), result.Sent.Count));
    }

    [Fact]
    public async Task SendAsync_WhenConflictForced_ThenSessionSent()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();
        laptop.WriteSession(Renamed(laptop.ReadSession(), "Client C"));

        var result = await laptop.SendAsync(force: true);

        Assert.Equal(3L, result.Sent.Single(upload => upload.Category == SyncCategory.Session).Version);
    }

    [Fact]
    public async Task SendAsync_WhenOtherPcSentNewerSessionAndNothingChangedHere_ThenNothingSentWithoutConflict()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();

        var result = await laptop.SendAsync();

        Assert.Equal((0, 0), (result.Sent.Count, result.Conflicts.Count));
    }

    [Fact]
    public async Task SendAsync_WhenNoteChangedHereButOtherPcSentNewerSession_ThenAskedToFetchWithoutUnresolvableConflict()
    {
        var categories = SyncCategoriesModel.Default with { Notes = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();
        var session = laptop.ReadSession();
        session.Workspaces[0].Note = "note écrite ici";
        laptop.WriteSession(session);

        var result = await laptop.SendAsync(force: true);

        Assert.Equal((0, 0, SyncCoordinatorMessages.FetchSessionFirst), (result.Sent.Count, result.Conflicts.Count, result.Warnings.Single()));
    }

    [Fact]
    public async Task LocalExport_WhenCategoryUnchecked_ThenNull()
    {
        var (desktop, _) = await _network.PairAsync(SyncCategoriesModel.Default with { Shortcuts = false });

        var export = desktop.Coordinator.LocalExport(SyncCategory.Shortcuts, desktop.Local);

        Assert.Null(export);
    }

    [Fact]
    public async Task LocalFingerprints_WhenSettingsChange_ThenOnlyThatCategoryChanges()
    {
        var (desktop, _) = await _network.PairAsync();
        var before = desktop.Coordinator.LocalFingerprints(desktop.Local, null);
        var shortcuts = new ShortcutSettingsRepository(desktop.Directory);
        var changed = shortcuts.Load();
        changed.LeaderTimeoutSeconds = 3;
        shortcuts.Save(changed);

        var after = desktop.Coordinator.LocalFingerprints(desktop.Local, null);

        Assert.Equal([SyncCategory.Shortcuts], before.Keys.Where(category => before[category] != after[category]));
    }

    internal static SessionModel Renamed(SessionModel session, string name)
    {
        session.Workspaces[0].Name = name;
        return session;
    }

    internal static SessionModel Browsing(SessionModel session, string url)
    {
        var browser = session.Workspaces[0].Tabs.SelectMany(tab => SplitTree.Panes(tab.Tree)).First(pane => pane.Kind == SessionLimits.BrowserPaneKind);
        browser.Url = url;
        return session;
    }

    public void Dispose() => _network.Dispose();
}
