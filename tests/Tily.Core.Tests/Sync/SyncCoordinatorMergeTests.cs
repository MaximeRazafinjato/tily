using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Tests.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorMergeTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task FetchAsync_WhenLocalHasOtherWorkspaces_ThenPreviewDefaultsToMergeAndClosesOnlyReplacedPanes()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local()));

        var preview = (await laptop.FetchAsync()).Pending!.Preview;

        Assert.Equal((SyncApplyMode.Merge, "local-browser, local-pane", 3), (preview.Mode, string.Join(", ", preview.Merge!.ClosedPanes.Order()), preview.Session!.ClosedPanes.Count));
    }

    [Fact]
    public async Task FetchAsync_WhenEveryLocalWorkspaceIsReplaced_ThenOnlyReplaceOffered()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();

        var preview = (await laptop.FetchAsync()).Pending!.Preview;

        Assert.Equal((SyncApplyMode.Replace, null, null), (preview.Mode, preview.Merge, preview.MergeRefused));
    }

    [Fact]
    public async Task FetchAsync_WhenMergeWouldExceedLimits_ThenMergeRefusedInPreview()
    {
        var (desktop, laptop) = await _network.PairAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local(), SyncSessionLimits.MaxBrowserPanes - 1));

        var preview = (await laptop.FetchAsync()).Pending!.Preview;

        Assert.Equal((SyncApplyMode.Replace, null, SyncSessionMessages.MergeTooLarge), (preview.Mode, preview.Merge, preview.MergeRefused));
    }

    [Fact]
    public async Task Apply_WhenMergeChosen_ThenLocalWorkspaceKeptAndHomonymReplaced()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local()));

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 1, SyncApplyMode.Merge);

        var workspaces = application.Session!.Workspaces;
        Assert.Equal(("Client A, Perso", "local-perso", false), (string.Join(", ", workspaces.Select(workspace => workspace.Name).Order()), workspaces.Single(workspace => workspace.Name == "Perso").Id, workspaces.Any(workspace => workspace.Id == "local-ws")));
    }

    [Fact]
    public async Task Apply_WhenMergeChosen_ThenOnlyReceivedWorkspaceQuarantined()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local()));

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 1, SyncApplyMode.Merge);

        Assert.Equal([application.Session!.Workspaces.Single(workspace => workspace.Name == "Client A").Id], laptop.Settings.Load().Quarantine.Workspaces);
    }

    [Fact]
    public async Task Apply_WhenMergeChosen_ThenBackupWrittenBeforeApplying()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local()));

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 1, SyncApplyMode.Merge);

        Assert.Equal(application.Backup, laptop.Backups.List().Single().Id);
    }

    [Fact]
    public async Task Apply_WhenMergeChosenAndLocalStructureChangedSincePreview_ThenRefused()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local()));
        var pending = (await laptop.FetchAsync()).Pending!;
        laptop.WriteSession(SyncCoordinatorSendTests.Renamed(laptop.ReadSession(), "Client Z"));

        var exception = Assert.Throws<SyncException>(() => laptop.Coordinator.Apply(pending, false, 1, SyncApplyMode.Merge));

        Assert.Equal(SyncCoordinatorMessages.LocalSessionChanged, exception.Message);
    }

    [Fact]
    public async Task Apply_WhenMergeNotOffered_ThenMergeRefused()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        var pending = (await laptop.FetchAsync()).Pending!;

        var exception = Assert.Throws<SyncException>(() => laptop.Coordinator.Apply(pending, false, 1, SyncApplyMode.Merge));

        Assert.Equal(SyncCoordinatorMessages.MergeUnavailable, exception.Message);
    }

    [Fact]
    public async Task SessionApplied_WhenMerged_ThenMergedSessionSentAsLocalChange()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local()));
        laptop.Saved(laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 1, SyncApplyMode.Merge));

        var sent = await laptop.SendAsync();

        Assert.Contains(SyncCategory.Session, sent.Sent.Select(upload => upload.Category));
    }

    [Fact]
    public async Task SessionApplied_WhenReplaced_ThenNothingSentBack()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        laptop.WriteSession(SyncSessionCodecMergeTests.WithPerso(SyncSessionFixture.Local()));
        laptop.Saved(laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 1, SyncApplyMode.Replace));

        var sent = await laptop.SendAsync();

        Assert.DoesNotContain(SyncCategory.Session, sent.Sent.Select(upload => upload.Category));
    }

    public void Dispose() => _network.Dispose();
}
