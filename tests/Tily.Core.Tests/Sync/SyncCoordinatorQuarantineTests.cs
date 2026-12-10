using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Tily.Core.Tests.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorQuarantineTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task Release_WhenWorkspaceRenamedByUser_ThenOnlyItLeavesQuarantine()
    {
        var pc = await QuarantinedAsync(new SyncQuarantineModel { Workspaces = ["local-ws", "autre"] });

        var quarantine = pc.Coordinator.Release(SyncReleaseKind.Workspace, "LOCAL-WS");

        Assert.Equal(["autre"], quarantine.Workspaces);
    }

    [Fact]
    public async Task Inherit_WhenTabReopenedWithNewIds_ThenNewIdsSavedInQuarantine()
    {
        var pc = await QuarantinedAsync(new SyncQuarantineModel { Tabs = ["local-tab"], TextPanes = ["local-pane"], UrlPanes = ["local-browser"] });
        var successors = new Dictionary<SyncReleaseKind, IReadOnlyDictionary<string, string>>
        {
            [SyncReleaseKind.Tab] = new Dictionary<string, string> { ["local-tab"] = "tab-rouvert" },
            [SyncReleaseKind.PaneText] = new Dictionary<string, string> { ["local-pane"] = "pane-rouvert", ["local-browser"] = "browser-rouvert" }
        };

        pc.Coordinator.Inherit(successors);

        var quarantine = pc.Settings.Load().Quarantine;
        Assert.Equal(("local-tab,tab-rouvert", "local-pane,pane-rouvert", "local-browser"), (string.Join(",", quarantine.Tabs), string.Join(",", quarantine.TextPanes), string.Join(",", quarantine.UrlPanes)));
    }

    [Fact]
    public async Task ValidateAll_WhenNamesNotesAddressesAndTextQuarantined_ThenOnlyTextKept()
    {
        var pc = await QuarantinedAsync(new SyncQuarantineModel { Workspaces = ["local-ws"], WorkspaceNotes = ["local-ws"], UrlPanes = ["local-browser"], TextPanes = ["local-pane"] });

        var quarantine = pc.Coordinator.ValidateAll();

        Assert.Equal(("local-pane", 1), (string.Join(",", quarantine.TextPanes), quarantine.Count));
    }

    [Fact]
    public async Task Prune_WhenIdsGoneFromSession_ThenRemovedWithTheirPendingUrls()
    {
        var pc = await QuarantinedAsync(new SyncQuarantineModel { Workspaces = ["local-ws", "disparu"], UrlPanes = ["disparu-pane"] });
        pc.Settings.Save(pc.Settings.Load() with { PendingUrls = new Dictionary<string, string> { ["disparu-pane"] = "https://example.com/", ["local-browser"] = "https://example.com/docs" } });

        var quarantine = pc.Coordinator.Prune(SyncSessionFixture.Local());

        Assert.Equal(("local-ws", "local-browser"), (string.Join(",", quarantine.Workspaces), string.Join(",", pc.Settings.Load().PendingUrls.Keys)));
    }

    [Fact]
    public async Task AcceptUrl_WhenPending_ThenAcceptedAndReleased()
    {
        var pc = await QuarantinedAsync(new SyncQuarantineModel { UrlPanes = ["local-browser"] });
        pc.Settings.Save(pc.Settings.Load() with { PendingUrls = new Dictionary<string, string> { ["local-browser"] = "https://example.com/docs" } });

        var url = pc.Coordinator.AcceptUrl("local-browser");

        var settings = pc.Settings.Load();
        Assert.Equal(("https://example.com/docs", "https://example.com/docs", 0, true), (url, string.Join(",", settings.AcceptedUrls), settings.PendingUrls.Count, settings.Quarantine.IsEmpty));
    }

    [Fact]
    public async Task ForgetUrl_WhenPaneNavigatedElsewhere_ThenPendingRemovedWithoutAcceptingIt()
    {
        var pc = await QuarantinedAsync(new SyncQuarantineModel { UrlPanes = ["local-browser"] });
        pc.Settings.Save(pc.Settings.Load() with { PendingUrls = new Dictionary<string, string> { ["local-browser"] = "https://example.com/docs", ["autre-pane"] = "https://example.com/" } });

        pc.Coordinator.ForgetUrl("LOCAL-BROWSER");

        var settings = pc.Settings.Load();
        Assert.Equal(("autre-pane", 0, "local-browser"), (string.Join(",", settings.PendingUrls.Keys), settings.AcceptedUrls.Count, string.Join(",", settings.Quarantine.UrlPanes)));
    }

    [Fact]
    public async Task Settings_WhenUnsafeUrlsAndFoldersStored_ThenFilteredOnLoad()
    {
        var pc = await QuarantinedAsync(SyncQuarantineModel.Empty);
        pc.Settings.Save(pc.Settings.Load() with
        {
            AcceptedUrls = ["file://serveur/partage", "https://example.com/docs"],
            ApprovedFolders = [@"\\serveur\partage", @"D:\Code"]
        });

        var settings = pc.Coordinator.Settings();

        Assert.Equal(("https://example.com/docs", @"D:\Code"), (string.Join(",", settings.AcceptedUrls), string.Join(",", settings.ApprovedFolders)));
    }

    [Theory]
    [InlineData(@"\\serveur\partage")]
    [InlineData(@"C:dossier")]
    [InlineData(@"D:\Code\..\Windows")]
    public async Task ApproveFolder_WhenNotLocalAbsolute_ThenRefused(string path)
    {
        var pc = await QuarantinedAsync(SyncQuarantineModel.Empty);

        var exception = Assert.Throws<SyncException>(() => pc.Coordinator.ApproveFolder(path));

        Assert.Equal(SyncCoordinatorMessages.InvalidFolder, exception.Message);
    }

    [Fact]
    public async Task ForgetFolder_WhenApproved_ThenRemoved()
    {
        var pc = await QuarantinedAsync(SyncQuarantineModel.Empty);
        pc.Coordinator.ApproveFolder(@"D:\Code");

        var folders = pc.Coordinator.ForgetFolder(@"d:\code");

        Assert.Empty(folders);
    }

    private async Task<SyncCoordinatorTestPc> QuarantinedAsync(SyncQuarantineModel quarantine)
    {
        var (desktop, _) = await _network.PairAsync();
        desktop.Settings.Save(desktop.Settings.Load() with { Quarantine = quarantine });
        return desktop;
    }

    public void Dispose() => _network.Dispose();
}
