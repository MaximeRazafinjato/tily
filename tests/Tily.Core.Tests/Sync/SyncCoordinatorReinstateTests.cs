using System.Text;
using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Tests.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorReinstateTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task FetchAsync_WhenNothingNewerAndLocalSessionChanged_ThenDriveCopyOffered()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Autre"));

        var pending = (await desktop.FetchAsync()).Pending!;

        Assert.Equal((true, true, desktop.Settings.Load().AcceptedFor(SyncCategory.Session)!.Version), (pending.Reinstate, pending.Preview.Reinstate, pending.Received[SyncCategory.Session].Version));
    }

    [Fact]
    public async Task FetchAsync_WhenEveryLocalWorkspaceClosed_ThenDriveCopyOfferedWithReplaceOnly()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        desktop.WriteSession(new SessionModel());

        var preview = (await desktop.FetchAsync()).Pending!.Preview;

        Assert.Equal((true, SyncApplyMode.Replace, null, 1), (preview.Reinstate, preview.Mode, preview.Merge, preview.Session!.Workspaces.After));
    }

    [Fact]
    public async Task Apply_WhenDriveCopyReinstated_ThenSessionRestoredAndUpToDateAfterwards()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Autre"));

        var application = desktop.Saved(desktop.Coordinator.Apply((await desktop.FetchAsync()).Pending!, false, 1));

        var fetched = await desktop.FetchAsync();
        Assert.Equal(("Client A", null, true), (application.Session!.Workspaces.Single().Name, fetched.Pending, fetched.UpToDate));
    }

    [Fact]
    public async Task FetchAsync_WhenNothingChanged_ThenUpToDate()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();

        var fetched = await desktop.FetchAsync();

        Assert.Equal((null, true), (fetched.Pending, fetched.UpToDate));
    }

    [Fact]
    public async Task FetchAsync_WhenOnlyPaneTextChanged_ThenUpToDate()
    {
        var (desktop, _) = await _network.PairAsync(SyncCategoriesModel.Default with { Text = true });
        desktop.WriteText("local-pane", "sortie du terminal");
        await desktop.SendAsync();
        desktop.WriteText("local-pane", "autre sortie du terminal");

        var fetched = await desktop.FetchAsync();

        Assert.Equal((null, true), (fetched.Pending, fetched.UpToDate));
    }

    [Fact]
    public async Task FetchAsync_WhenAutomatic_ThenDriveCopyNotOffered()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Autre"));

        var fetched = await desktop.Coordinator.FetchAsync(new SyncFetchRequestModel(desktop.Local, Automatic: true), CancellationToken.None);

        Assert.Null(fetched.Pending);
    }

    [Fact]
    public async Task FetchAsync_WhenDriveHoldsOlderVersion_ThenRollbackRefusedAndNothingOffered()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        var older = await SessionBlobAsync(desktop);
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();
        await ReplaceSessionBlobAsync(desktop, older);
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Autre"));

        var fetched = await desktop.FetchAsync();

        Assert.Equal((null, SyncCoordinatorMessages.Refused(SyncCategory.Session, SyncMessages.Rollback)), (fetched.Pending, fetched.Warnings.Single()));
    }

    [Fact]
    public async Task FetchAsync_WhenDriveBlobDiffersAtAcceptedVersion_ThenRefusedAndNothingOffered()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        var version = desktop.Settings.Load().AcceptedFor(SyncCategory.Session)!.Version;
        var dataKey = desktop.Pc.CurrentDataKey();
        var header = new SyncBlobHeaderModel(SyncCategory.Session, version, desktop.Pc.Id, desktop.Pc.Head().DataKeyId);
        var forged = SyncBlobCodec.Seal(header, Encoding.UTF8.GetBytes(SyncSessionFixture.Json(workspaceName: "Piège")), dataKey, desktop.Pc.DeviceKeys.SigningPrivate);
        await ReplaceSessionBlobAsync(desktop, forged);
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Autre"));

        var fetched = await desktop.FetchAsync();

        Assert.Equal((null, SyncCoordinatorMessages.Refused(SyncCategory.Session, SyncMessages.ConcurrentVersion)), (fetched.Pending, fetched.Warnings.Single()));
    }

    [Fact]
    public async Task Apply_WhenAcceptedChangedSinceReinstatePreview_ThenOutdated()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Autre"));
        var pending = (await desktop.FetchAsync()).Pending!;
        await desktop.SendAsync();

        var exception = Assert.Throws<SyncException>(() => desktop.Coordinator.Apply(pending, false, 1));

        Assert.Equal(SyncCoordinatorMessages.OutdatedPreview, exception.Message);
    }

    private async Task<byte[]> SessionBlobAsync(SyncCoordinatorTestPc pc)
    {
        var file = await _network.Engines.FileNamedAsync(SyncContentKeys.FileNameOf(pc.Pc.CurrentDataKey(), SyncCategory.Session));
        return (await _network.Engines.Drive.ReadAsync(file, 16 * 1024 * 1024, _network.Token))!;
    }

    private async Task ReplaceSessionBlobAsync(SyncCoordinatorTestPc pc, byte[] blob)
    {
        var file = await _network.Engines.FileNamedAsync(SyncContentKeys.FileNameOf(pc.Pc.CurrentDataKey(), SyncCategory.Session));
        await _network.Engines.Drive.DeleteAsync(file.Id, _network.Token);
        await _network.Engines.Drive.CreateAsync(file.Name, blob, _network.Token);
    }

    public void Dispose() => _network.Dispose();
}
