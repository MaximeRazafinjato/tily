using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEngineConcurrencyTests
{
    private const int MaxRaces = 30;

    [Fact]
    public async Task RenameAsync_WhenRaceLost_ThenOwnFilesDeletedAndRetriedOnWinnerHead()
    {
        for (var race = 0; race < MaxRaces; race++)
        {
            using var network = new SyncEngineNetwork();
            var (racer, rival) = await RaceAsync(network);
            var racerView = await racer.Engine.RefreshRegistryAsync(network.Token);
            if (racerView.Sequence != 3)
            {
                continue;
            }

            var rivalView = await rival.Engine.RefreshRegistryAsync(network.Token);
            Assert.Equal(new[] { "BUREAU-2", "PORTABLE-2" }, rivalView.Devices.Select(device => device.Name));
            Assert.Single(SyncDriveNames.Registries(await network.FilesAsync()));
            return;
        }

        Assert.Fail("Aucune course perdue en " + MaxRaces + " essais.");
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenOwnLatestRenameLostTheRace_ThenWinnerAdoptedWithoutDivergence()
    {
        for (var race = 0; race < MaxRaces; race++)
        {
            using var network = new SyncEngineNetwork();
            var (racer, rival) = await RaceAsync(network);
            var racerView = await racer.Engine.RefreshRegistryAsync(network.Token);
            if (racerView.Sequence != 2)
            {
                continue;
            }

            var rivalView = await rival.Engine.RefreshRegistryAsync(network.Token);
            Assert.Equal(new[] { "BUREAU-2", "PORTABLE" }, rivalView.Devices.Select(device => device.Name));
            Assert.Equal(racer.Registry.Load()!.HeadHash, rival.Registry.Load()!.HeadHash);
            return;
        }

        Assert.Fail("Aucune course gagnée en " + MaxRaces + " essais.");
    }

    [Fact]
    public async Task Operations_WhenRepeated_ThenOneRegistryOneKeyringAndOneFilePerCategory()
    {
        using var network = new SyncEngineNetwork();
        var (desktop, _) = await network.ActivatedAsync("PC-BUREAU");
        var laptop = await network.PairedAsync(desktop, "PORTABLE");
        await desktop.Engine.RefreshRegistryAsync(network.Token);
        await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("un"), 1, network.Token);
        await laptop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("deux"), 2, network.Token);
        await laptop.Engine.RenameAsync("PORTABLE-2", network.Token);

        var files = await network.FilesAsync();

        Assert.Equal(3, files.Select(file => file.Name).Distinct().Count());
        Assert.Equal(3, files.Count);
        Assert.All(files, file => Assert.Contains(file.Size % SyncPadding.MinBucket, new long[] { 0, SyncBlobCodec.Overhead }));
    }

    [Fact]
    public async Task RenameAsync_WhenRivalRegistryUnreadable_ThenFailsAndOwnFilesWithdrawn()
    {
        using var network = new SyncEngineNetwork();
        var (desktop, _) = await network.ActivatedAsync("PC-BUREAU");
        var laptop = await network.PairedAsync(desktop, "PORTABLE");
        var interceptor = new InterceptingSyncStore(network.Drive);
        var racer = network.Restarted(desktop, interceptor);
        var headBefore = racer.Registry.Load()!.HeadHash;
        interceptor.BeforeCreate = async _ =>
        {
            await laptop.Engine.RenameAsync("PORTABLE-2", network.Token);
            interceptor.FailsReading = file => file.Name == SyncDriveNames.Registry(2);
        };

        var exception = await Assert.ThrowsAsync<SyncException>(() => racer.Engine.RenameAsync("BUREAU-2", network.Token));

        Assert.Equal(InterceptingSyncStore.UnavailableMessage, exception.Message);
        Assert.Equal(headBefore, racer.Registry.Load()!.HeadHash);
        Assert.Equal(2, (await network.FilesAsync()).Count);
    }

    private static async Task<(SyncEngineTestPc Racer, SyncEngineTestPc Rival)> RaceAsync(SyncEngineNetwork network)
    {
        var (desktop, _) = await network.ActivatedAsync("PC-BUREAU");
        var laptop = await network.PairedAsync(desktop, "PORTABLE");
        var interceptor = new InterceptingSyncStore(network.Drive);
        var racer = network.Pc("PC-BUREAU", interceptor);
        racer.Keys.Save(desktop.DeviceKeys);
        racer.Registry.Save(desktop.Registry.Load()!);
        interceptor.BeforeCreate = _ => laptop.Engine.RenameAsync("PORTABLE-2", network.Token);
        await racer.Engine.RenameAsync("BUREAU-2", network.Token);
        return (racer, laptop);
    }
}
