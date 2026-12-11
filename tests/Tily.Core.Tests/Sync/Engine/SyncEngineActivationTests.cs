using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEngineActivationTests : IDisposable
{
    private readonly SyncEngineNetwork _network = new();

    [Fact]
    public async Task InspectAsync_WhenDriveEmpty_ThenEmpty()
    {
        var pc = _network.Pc("PC-BUREAU");

        var status = await pc.Engine.InspectAsync(_network.Token);

        Assert.Equal(SyncRemoteStatus.Empty, status.Status);
    }

    [Fact]
    public async Task ActivateAsync_WhenFirstPc_ThenPairedWithItselfAsOnlyDevice()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");

        var status = await desktop.Engine.InspectAsync(_network.Token);

        Assert.Equal(SyncRemoteStatus.Paired, status.Status);
        Assert.Equal(("PC-BUREAU", true, SyncSecrets.RecoveryKeyLength), (status.Registry!.Devices.Single().Name, status.Registry.Devices.Single().Current, recoveryKey.Replace("-", string.Empty).Length));
    }

    [Fact]
    public async Task ActivateAsync_WhenDone_ThenRecoveryKeyWrittenNowhereLocally()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");

        var files = Directory.EnumerateFiles(desktop.Directory, "*", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(_network.DriveDirectory))
            .Select(path => Encoding.UTF8.GetString(File.ReadAllBytes(path)));

        Assert.DoesNotContain(files, content => content.Contains(recoveryKey, StringComparison.Ordinal) || content.Contains(recoveryKey.Replace("-", string.Empty), StringComparison.Ordinal));
    }

    [Fact]
    public async Task InspectAsync_WhenAnotherPcActivated_ThenInitialized()
    {
        await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");

        var status = await laptop.Engine.InspectAsync(_network.Token);

        Assert.Equal(SyncRemoteStatus.Initialized, status.Status);
    }

    [Fact]
    public async Task ActivateAsync_WhenDriveAlreadyInitialized_ThenRefused()
    {
        await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.ActivateAsync("PORTABLE", _network.Token));

        Assert.Equal(SyncEngineMessages.AlreadyInitialized, exception.Message);
    }

    [Fact]
    public async Task ActivateAsync_WhenPairedPcFindsDriveEmptied_ThenRefusedAndLocalStateKept()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var local = desktop.Registry.Load()!;
        await _network.Drive.DeleteAllAsync(_network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.ActivateAsync("PC-BUREAU", _network.Token));

        Assert.Equal(SyncEngineMessages.LocalStatePresent, exception.Message);
        Assert.Equal(local.HeadHash, desktop.Registry.Load()!.HeadHash);
        Assert.Empty(await _network.FilesAsync());
    }

    [Fact]
    public async Task ActivateAsync_WhenNameInvalid_ThenRefusedInFrench()
    {
        var pc = _network.Pc("PC");

        var exception = await Assert.ThrowsAsync<SyncException>(() => pc.Engine.ActivateAsync("PC\u202E", _network.Token));

        Assert.Equal(SyncEngineMessages.InvalidDeviceName, exception.Message);
    }

    [Fact]
    public async Task ActivateAsync_WhenDone_ThenDriveHoldsOpaqueNamesAndBucketSizes()
    {
        await _network.ActivatedAsync("PC-BUREAU");

        var files = await _network.FilesAsync();

        Assert.Equal(2, files.Count);
        Assert.All(files, file => Assert.True(SyncStoreNames.IsValid(file.Name) && file.Size % SyncPadding.MinBucket == 0));
        Assert.DoesNotContain(files.Select(file => File.ReadAllText(Path.Combine(_network.DriveDirectory, file.Name + "." + file.Id))), content => content.Contains("PC-BUREAU", StringComparison.Ordinal));
    }

    [Fact]
    public async Task InspectAsync_WhenDeviceKeyLost_ThenKeysLost()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        desktop.Keys.Delete();

        var status = await desktop.Engine.InspectAsync(_network.Token);

        Assert.Equal(SyncRemoteStatus.KeysLost, status.Status);
    }

    [Fact]
    public async Task InspectAsync_WhenDriveEmptied_ThenRemoteMissing()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        await _network.Drive.DeleteAllAsync(_network.Token);

        var status = await desktop.Engine.InspectAsync(_network.Token);

        Assert.Equal(SyncRemoteStatus.RemoteMissing, status.Status);
    }

    [Fact]
    public async Task RepublishAsync_WhenDriveEmptied_ThenChainAndContentReadableByOtherPc()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        await _network.Drive.DeleteAllAsync(_network.Token);

        var uploads = await desktop.Engine.RepublishAsync(
            category => category == SyncCategory.Shortcuts ? SyncEngineNetwork.Payload("raccourcis") : null,
            new Dictionary<SyncCategory, long> { [SyncCategory.Shortcuts] = 4 },
            _network.Token);
        var received = await laptop.Engine.DownloadAsync(SyncCategory.Shortcuts, null, 0, _network.Token);

        Assert.Equal(5, uploads.Single().Version);
        Assert.Equal(("raccourcis", 5L), (Encoding.UTF8.GetString(received!.Payload), received.Version));
        Assert.Equal(SyncRemoteStatus.Paired, (await desktop.Engine.InspectAsync(_network.Token)).Status);
    }

    [Fact]
    public async Task RepublishAsync_WhenRegistryStillPresent_ThenRefused()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.RepublishAsync(_ => null, new Dictionary<SyncCategory, long>(), _network.Token));

        Assert.Equal(SyncEngineMessages.RemotePresent, exception.Message);
    }

    [Fact]
    public async Task InspectAsync_WhenDriveRestartedByAnotherPc_ThenDiverged()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        await _network.Drive.DeleteAllAsync(_network.Token);
        await _network.ActivatedAsync("INTRUS");

        var status = await desktop.Engine.InspectAsync(_network.Token);

        Assert.Equal(SyncRemoteStatus.Diverged, status.Status);
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenDriveRegistryRolledBack_ThenDivergedWithRollbackMessage()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var genesis = Directory.GetFiles(_network.DriveDirectory).Select(path => (path, File.ReadAllBytes(path))).ToList();
        await _network.PairedAsync(desktop, "PORTABLE");
        await _network.Drive.DeleteAllAsync(_network.Token);
        genesis.ForEach(file => File.WriteAllBytes(file.path, file.Item2));

        var exception = await Assert.ThrowsAsync<SyncRemoteStateException>(() => desktop.Engine.RefreshRegistryAsync(_network.Token));

        Assert.Equal((SyncRemoteStatus.Diverged, SyncMessages.RegistryRollback), (exception.Status, exception.Message));
    }

    [Fact]
    public async Task ResetAsync_WhenCalled_ThenDriveAndLocalStateErased()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");

        await desktop.Engine.ResetAsync(_network.Token);

        Assert.Empty(await _network.FilesAsync());
        Assert.Equal((false, (SyncLocalRegistryModel?)null), (desktop.Keys.Exists, desktop.Registry.Load()));
    }

    [Fact]
    public async Task GenesisHash_WhenActivated_ThenMatchesFirstEntryOfDriveRegistry()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");

        var registry = await _network.RegistryAsync();

        Assert.Equal(SyncRegistryChain.HashOf(registry.Entries[0]), desktop.Engine.GenesisHash());
    }

    public void Dispose() => _network.Dispose();
}
