using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEngineRotationTests : IDisposable
{
    private const string Passphrase = "girafe velours tonnerre lanterne cerise boussole";

    private readonly SyncEngineNetwork _network = new();

    [Fact]
    public async Task RemoveDeviceAsync_WhenOtherPc_ThenRemovedPcLearnsItAndLosesItsDataKeys()
    {
        var (desktop, laptop, _) = await ThreePcsAsync();

        await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        var update = await laptop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.True(update.ThisDeviceRemoved);
        Assert.Empty(laptop.DeviceKeys.DataKeys);
        Assert.Equal(SyncRemoteStatus.ThisRemoved, (await laptop.Engine.InspectAsync(_network.Token)).Status);
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenOtherPc_ThenRemovedPcCannotUploadAnymore()
    {
        var (desktop, laptop, _) = await ThreePcsAsync();
        await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        await laptop.Engine.RefreshRegistryAsync(_network.Token);

        var exception = await Assert.ThrowsAsync<SyncRemoteStateException>(() => laptop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("x"), 5, _network.Token));

        Assert.Equal((SyncRemoteStatus.ThisRemoved, SyncMessages.DeviceRemoved), (exception.Status, exception.Message));
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenOtherPc_ThenNewRecoveryKeyAndPassphraseInvalidated()
    {
        var (desktop, laptop, _) = await ThreePcsAsync();
        await desktop.Engine.SetPassphraseAsync("girafe velours tonnerre lanterne cerise boussole", null, _ => null, _network.Token);

        var rotation = await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        var registry = await _network.RegistryAsync();

        Assert.NotNull(rotation.RecoveryKey);
        Assert.Null(desktop.Head().Passphrase);
        Assert.DoesNotContain(registry.Endorsements, endorsement => endorsement.Kind == "passphrase");
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenOldRegistryAndKeyringReinjectedAfterRemoval_ThenOldRecoveryKeyStale()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        var before = Directory.GetFiles(_network.DriveDirectory).Select(path => (Path: path, Content: File.ReadAllBytes(path))).ToList();
        var rotation = await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        before.ForEach(file => File.WriteAllBytes(file.Path, file.Content));
        var joining = _network.Pc("TOUR");

        var stale = await Assert.ThrowsAsync<SyncException>(() => joining.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token));
        var review = await joining.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, rotation.RecoveryKey!), _network.Token);

        Assert.Equal(SyncMessages.StaleRecoveryKey, stale.Message);
        Assert.Equal("PC-BUREAU", review.Devices.Single().Name);
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenOldRegistryAndKeyringReinjectedAfterRemoval_ThenOldPassphraseRefused()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        await desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, _network.Token);
        var before = Directory.GetFiles(_network.DriveDirectory).Select(path => (Path: path, Content: File.ReadAllBytes(path))).ToList();
        await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        before.ForEach(file => File.WriteAllBytes(file.Path, file.Content));

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Pc("TOUR").Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Passphrase, Passphrase), _network.Token));

        Assert.Equal(SyncMessages.NoPassphrase, exception.Message);
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenCategoryUnreadable_ThenFailsWithoutDeletingIt()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        await tower.Engine.UploadAsync(SyncCategory.Preferences, SyncEngineNetwork.Payload("préférences"), 2, _network.Token);
        var name = SyncContentKeys.FileNameOf(tower.CurrentDataKey(), SyncCategory.Preferences);
        var interceptor = new InterceptingSyncStore(_network.Drive) { FailsReading = file => file.Name == name };

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Restarted(desktop, interceptor).Engine.RemoveDeviceAsync(laptop.Id, _ => SyncEngineNetwork.Payload("locales"), _network.Token));

        Assert.Equal(InterceptingSyncStore.UnavailableMessage, exception.Message);
        Assert.Contains(await _network.FilesAsync(), file => file.Name == name);
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenContentUnreadableOnceRegistryCommitted_ThenContentReadBeforeAndMigrated()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        await tower.Engine.UploadAsync(SyncCategory.Preferences, SyncEngineNetwork.Payload("préférences"), 2, _network.Token);
        var name = SyncContentKeys.FileNameOf(tower.CurrentDataKey(), SyncCategory.Preferences);
        var committing = false;
        var interceptor = new InterceptingSyncStore(_network.Drive)
        {
            BeforeCreate = _ =>
            {
                committing = true;
                return Task.CompletedTask;
            },
            FailsReading = file => committing && file.Name == name
        };

        await _network.Restarted(desktop, interceptor).Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var received = await tower.Engine.DownloadAsync(SyncCategory.Preferences, null, 0, _network.Token);

        Assert.Equal(("préférences", 3L), (Encoding.UTF8.GetString(received!.Payload), received.Version));
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenRemovedPcEmittedCategory_ThenNeverResignedButDeletedWithWarning()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        await laptop.Engine.UploadAsync(SyncCategory.Notes, SyncEngineNetwork.Payload("note du portable"), 4, _network.Token);

        var rotation = await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var received = await tower.Engine.DownloadAsync(SyncCategory.Notes, null, 0, _network.Token);

        Assert.Equal([SyncCategory.Notes], rotation.Deleted);
        Assert.Equal(SyncEngineMessages.CategoryDeleted(SyncCategory.Notes), rotation.Warnings.Single());
        Assert.Null(received);
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenRemovedPcEmittedCheckedCategory_ThenLocalExportSentInstead()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        await laptop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session du portable"), 4, _network.Token);

        var rotation = await desktop.Engine.RemoveDeviceAsync(laptop.Id, category => category == SyncCategory.Session ? SyncEngineNetwork.Payload("session locale") : null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var received = await tower.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token);

        Assert.True(rotation.Categories.Single().FromLocalExport);
        Assert.Equal(("session locale", 5L, desktop.Id), (Encoding.UTF8.GetString(received!.Payload), received.Version, received.Emitter));
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenRemainingPcEmittedCategory_ThenResealedUnderNewKeyAndOldFilesGone()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        var oldName = SyncContentKeys.FileNameOf(tower.CurrentDataKey(), SyncCategory.Preferences);
        await tower.Engine.UploadAsync(SyncCategory.Preferences, SyncEngineNetwork.Payload("préférences"), 2, _network.Token);

        await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var received = await tower.Engine.DownloadAsync(SyncCategory.Preferences, null, 0, _network.Token);
        var files = await _network.FilesAsync();

        Assert.Equal(("préférences", 3L), (Encoding.UTF8.GetString(received!.Payload), received.Version));
        Assert.DoesNotContain(files, file => file.Name == oldName);
        Assert.Equal(3, files.Count);
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenThisPc_ThenLocalStateForgottenAndOthersFollowRotation()
    {
        var (desktop, laptop, _) = await ThreePcsAsync();

        var rotation = await laptop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        var update = await desktop.Engine.RefreshRegistryAsync(_network.Token);
        await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("après"), 1, _network.Token);

        Assert.Null(rotation.RecoveryKey);
        Assert.False(laptop.Keys.Exists);
        Assert.Equal((true, 2), (update.Rotated, update.Devices.Count));
        Assert.DoesNotContain(update.Devices, device => device.Name == "PORTABLE");
    }

    [Fact]
    public async Task AdoptDepartureAsync_WhenPcRemovedItself_ThenContentResealedUnderNewKeyAndOldFilesGone()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        var oldName = SyncContentKeys.FileNameOf(tower.CurrentDataKey(), SyncCategory.Preferences);
        await tower.Engine.UploadAsync(SyncCategory.Preferences, SyncEngineNetwork.Payload("préférences"), 2, _network.Token);
        await laptop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);

        await desktop.Engine.RefreshRegistryAsync(_network.Token);
        var adoption = await desktop.Engine.AdoptDepartureAsync(_ => null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var received = await tower.Engine.DownloadAsync(SyncCategory.Preferences, null, 0, _network.Token);

        Assert.Equal((SyncCategory.Preferences, false), (adoption.Categories.Single().Category, adoption.Categories.Single().FromLocalExport));
        Assert.Equal(("préférences", 3L, desktop.Id), (Encoding.UTF8.GetString(received!.Payload), received.Version, received.Emitter));
        Assert.DoesNotContain(await _network.FilesAsync(), file => file.Name == oldName);
    }

    [Fact]
    public async Task AdoptDepartureAsync_WhenDepartedPcEmittedCategory_ThenNeverResignedButReplacedByLocalExport()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        await laptop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session du portable"), 4, _network.Token);
        await laptop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);

        await desktop.Engine.RefreshRegistryAsync(_network.Token);
        await desktop.Engine.AdoptDepartureAsync(category => category == SyncCategory.Session ? SyncEngineNetwork.Payload("session locale") : null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var received = await tower.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token);

        Assert.Equal(("session locale", 5L, desktop.Id), (Encoding.UTF8.GetString(received!.Payload), received.Version, received.Emitter));
    }

    [Fact]
    public async Task AdoptDepartureAsync_WhenAlreadyAdoptedByAnotherPc_ThenNothingResealedTwice()
    {
        var (desktop, laptop, tower) = await ThreePcsAsync();
        await tower.Engine.UploadAsync(SyncCategory.Preferences, SyncEngineNetwork.Payload("préférences"), 2, _network.Token);
        await laptop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        await desktop.Engine.RefreshRegistryAsync(_network.Token);
        await desktop.Engine.AdoptDepartureAsync(_ => null, _network.Token);

        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var adoption = await tower.Engine.AdoptDepartureAsync(_ => null, _network.Token);
        var versions = await tower.Engine.VersionsAsync(_network.Token);

        Assert.Empty(adoption.Categories);
        Assert.Equal((3L, desktop.Id), (versions.Categories[SyncCategory.Preferences].Version, versions.Categories[SyncCategory.Preferences].Emitter));
    }

    [Fact]
    public async Task RenewRecoveryKeyAsync_WhenRenewed_ThenOldKeyStaleAndNewKeyJoins()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");

        var rotation = await desktop.Engine.RenewRecoveryKeyAsync(_ => null, _network.Token);
        var joining = _network.Pc("PORTABLE");
        var stale = await Assert.ThrowsAsync<SyncException>(() => joining.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token));
        var review = await joining.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, rotation.RecoveryKey!), _network.Token);

        Assert.Equal(SyncMessages.StaleRecoveryKey, stale.Message);
        Assert.Single(review.Devices);
    }

    [Fact]
    public async Task RenameAsync_WhenRenamed_ThenOtherPcSeesNewName()
    {
        var (desktop, laptop, _) = await ThreePcsAsync();

        await laptop.Engine.RenameAsync("PORTABLE-2", _network.Token);
        var update = await desktop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Contains(update.Devices, device => device.Name == "PORTABLE-2" && device.Id == laptop.Id);
    }

    [Fact]
    public async Task RenameAsync_WhenNameTakenIgnoringCase_ThenDuplicate()
    {
        var (_, laptop, _) = await ThreePcsAsync();

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.RenameAsync("tour", _network.Token));

        Assert.Equal(SyncMessages.DuplicateDeviceName, exception.Message);
    }

    [Fact]
    public async Task RemoveDeviceAsync_WhenUnknownId_ThenRefused()
    {
        var (desktop, _, _) = await ThreePcsAsync();

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.RemoveDeviceAsync(SyncKeys.NewId(), _ => null, _network.Token));

        Assert.Equal(SyncEngineMessages.UnknownDevice, exception.Message);
    }

    private async Task<(SyncEngineTestPc Desktop, SyncEngineTestPc Laptop, SyncEngineTestPc Tower)> ThreePcsAsync()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        var tower = await _network.PairedAsync(desktop, "TOUR");
        await laptop.Engine.RefreshRegistryAsync(_network.Token);
        return (desktop, laptop, tower);
    }

    public void Dispose() => _network.Dispose();
}
