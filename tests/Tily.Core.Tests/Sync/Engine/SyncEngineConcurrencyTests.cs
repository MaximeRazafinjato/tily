using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEngineConcurrencyTests
{
    private const int MaxRaces = 30;
    private const int MaxForkAttempts = 256;
    private const string Passphrase = "girafe velours tonnerre lanterne cerise boussole";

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

    [Theory]
    [InlineData("remove")]
    [InlineData("passphrase")]
    [InlineData("recovery")]
    public async Task RefreshRegistryAsync_WhenOwnRotationReplacedBySmallerForkOfSameSequence_ThenDiverged(string operation)
    {
        using var network = new SyncEngineNetwork();
        var (desktop, _) = await network.ActivatedAsync("PC-BUREAU");
        await network.PairedAsync(desktop, "PORTABLE");
        var tower = await network.PairedAsync(desktop, "TOUR");
        var parent = await network.RegistryAsync();
        var parentKey = desktop.CurrentDataKey();
        await (operation switch
        {
            "remove" => desktop.Engine.RemoveDeviceAsync(tower.Id, _ => null, network.Token),
            "passphrase" => desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, network.Token),
            _ => desktop.Engine.RenewRecoveryKeyAsync(_ => null, network.Token)
        });
        var fork = ForkedRename(parent, parentKey, tower, desktop.Registry.Load()!.HeadHash);
        await network.Drive.DeleteAsync((await network.FileNamedAsync(SyncDriveNames.Registry(parent.Entries.Count))).Id, network.Token);
        await network.Drive.CreateAsync(SyncDriveNames.Registry(parent.Entries.Count), SyncJson.Write(fork), network.Token);

        var exception = await Assert.ThrowsAsync<SyncRemoteStateException>(() => desktop.Engine.RefreshRegistryAsync(network.Token));

        Assert.Equal(SyncRemoteStatus.Diverged, exception.Status);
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

    private static SyncRegistryFileModel ForkedRename(SyncRegistryFileModel parent, byte[] dataKey, SyncEngineTestPc signer, string headHashToBeat)
    {
        var parentRecord = parent.Entries[^1];
        var previous = SyncJson.Read<SyncRegistryEntryModel>(Convert.FromBase64String(parentRecord.Payload));
        var sequence = parent.Entries.Count;
        var names = SyncRegistryNames.Open(dataKey, previous.Sequence, previous.Names)!
            .Select(name => name.Id == signer.Id ? name with { Name = signer.Name + "-2" } : name)
            .ToList();
        for (var second = 1; second <= MaxForkAttempts; second++)
        {
            var entry = previous with
            {
                Sequence = sequence,
                Previous = SyncRegistryChain.HashOf(parentRecord),
                Kind = SyncEnums.Name(SyncRegistryKind.Rename),
                Signer = signer.Id,
                At = previous.At.AddSeconds(second),
                Names = SyncRegistryNames.Seal(dataKey, sequence, names)
            };
            var fork = SyncRegistryChain.Append(parent, entry, signer.DeviceKeys.SigningPrivate, null);
            if (string.CompareOrdinal(SyncRegistryChain.HashOf(fork.Entries[^1]), headHashToBeat) < 0)
            {
                return fork;
            }
        }

        throw new InvalidOperationException("Aucune fourche de hachage plus petit trouvée.");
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
