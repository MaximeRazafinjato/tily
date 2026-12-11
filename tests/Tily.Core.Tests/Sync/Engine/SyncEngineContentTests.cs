using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEngineContentTests : IDisposable
{
    private readonly SyncEngineNetwork _network = new();

    [Fact]
    public async Task DownloadAsync_WhenOtherPcUploaded_ThenPayloadVersionAndEmitterReturned()
    {
        var (desktop, laptop) = await PairAsync();
        var upload = await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);

        var received = await laptop.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token);

        Assert.Equal(("session", 3L, desktop.Id, upload.Blob), (Encoding.UTF8.GetString(received!.Payload), received.Version, received.Emitter, received.Blob));
    }

    [Fact]
    public async Task DownloadAsync_WhenNothingUploaded_ThenNull()
    {
        var (_, laptop) = await PairAsync();

        var received = await laptop.Engine.DownloadAsync(SyncCategory.Notes, null, 0, _network.Token);

        Assert.Null(received);
    }

    [Fact]
    public async Task DownloadAsync_WhenSameVersionAndBlobAccepted_ThenNothingNew()
    {
        var (desktop, laptop) = await PairAsync();
        var upload = await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);

        var received = await laptop.Engine.DownloadAsync(SyncCategory.Session, Accepted(3, upload.Blob), 0, _network.Token);

        Assert.Null(received);
    }

    [Fact]
    public async Task DownloadAsync_WhenSameVersionWithOtherBlobAccepted_ThenConcurrentVersion()
    {
        var (desktop, laptop) = await PairAsync();
        await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.DownloadAsync(SyncCategory.Session, Accepted(3, SyncHex.Hash([1])), 0, _network.Token));

        Assert.Equal(SyncMessages.ConcurrentVersion, exception.Message);
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(0, 4)]
    public async Task DownloadAsync_WhenVersionBelowAcceptedOrMinimum_ThenRollback(long acceptedVersion, long minimum)
    {
        var (desktop, laptop) = await PairAsync();
        await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);
        var accepted = acceptedVersion == 0 ? null : Accepted(acceptedVersion, SyncHex.Hash([1]));

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.DownloadAsync(SyncCategory.Session, accepted, minimum, _network.Token));

        Assert.Equal(SyncMessages.Rollback, exception.Message);
    }

    [Fact]
    public async Task DownloadAsync_WhenVersionJumpsTooFar_ThenVersionJump()
    {
        var (desktop, laptop) = await PairAsync();
        await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 2 + SyncEngine.MaxVersionJump, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.DownloadAsync(SyncCategory.Session, Accepted(1, SyncHex.Hash([1])), 0, _network.Token));

        Assert.Equal(SyncMessages.VersionJump, exception.Message);
    }

    [Fact]
    public async Task DownloadAsync_WhenBlobTampered_ThenRefusedWholeAsBadSignature()
    {
        var (desktop, laptop) = await PairAsync();
        var upload = await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);
        var path = Directory.GetFiles(_network.DriveDirectory).Single(file => SyncHex.Hash(File.ReadAllBytes(file)) == upload.Blob);
        var bytes = File.ReadAllBytes(path);
        bytes[SyncBlobCodec.HeaderBytes + SyncBlobCodec.NonceBytes] ^= 1;
        File.WriteAllBytes(path, bytes);

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token));

        Assert.Equal(SyncMessages.BadSignature, exception.Message);
    }

    [Fact]
    public async Task UploadAsync_WhenOlderFileExists_ThenOldFileDeletedAndNewIdCreated()
    {
        var (desktop, _) = await PairAsync();
        await desktop.Engine.UploadAsync(SyncCategory.Shortcuts, SyncEngineNetwork.Payload("un"), 1, _network.Token);
        var name = SyncContentKeys.FileNameOf(desktop.CurrentDataKey(), SyncCategory.Shortcuts);
        var first = await _network.FileNamedAsync(name);

        await desktop.Engine.UploadAsync(SyncCategory.Shortcuts, SyncEngineNetwork.Payload("deux"), 2, _network.Token);
        var second = await _network.FileNamedAsync(name);

        Assert.NotEqual(first.Id, second.Id);
    }

    [Fact]
    public async Task UploadAsync_WhenOtherPcAlreadySentSameVersion_ThenConflictAndOwnFileDeleted()
    {
        var (desktop, laptop) = await PairAsync();
        var theirs = await laptop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("portable"), 2, _network.Token);

        var mine = await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("bureau"), 2, _network.Token);
        var received = await desktop.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token);

        Assert.True(mine.Conflict);
        Assert.Equal(theirs.Blob, received!.Blob);
    }

    [Fact]
    public async Task UploadAsync_WhenRivalFileUnreadable_ThenFailsKeepsRivalAndWithdrawsOwnFile()
    {
        var (desktop, laptop) = await PairAsync();
        var theirs = await laptop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("portable"), 2, _network.Token);
        var name = SyncContentKeys.FileNameOf(desktop.CurrentDataKey(), SyncCategory.Session);
        var rival = await _network.FileNamedAsync(name);
        var interceptor = new InterceptingSyncStore(_network.Drive) { FailsReading = file => file.Id == rival.Id };

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Restarted(desktop, interceptor).Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("bureau"), 3, _network.Token));

        Assert.Equal(InterceptingSyncStore.UnavailableMessage, exception.Message);
        Assert.Equal(rival.Id, (await _network.FileNamedAsync(name)).Id);
        Assert.Equal(theirs.Blob, (await laptop.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token))!.Blob);
    }

    [Fact]
    public async Task VersionsAsync_WhenUploaded_ThenVersionAndEmitterPerCategory()
    {
        var (desktop, laptop) = await PairAsync();
        await desktop.Engine.UploadAsync(SyncCategory.Preferences, SyncEngineNetwork.Payload("p"), 7, _network.Token);

        var versions = await laptop.Engine.VersionsAsync(_network.Token);

        Assert.Equal((7L, desktop.Id, 0L), (versions.VersionOf(SyncCategory.Preferences), versions.Categories[SyncCategory.Preferences].Emitter, versions.VersionOf(SyncCategory.Text)));
    }

    [Fact]
    public async Task DownloadAsync_WhenBlobSignedByRemovedPc_ThenUnknownDevice()
    {
        var (desktop, laptop) = await PairAsync();
        var tower = await _network.PairedAsync(desktop, "TOUR");
        var removedKeys = laptop.DeviceKeys;
        await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var dataKey = desktop.CurrentDataKey();
        var forged = SyncBlobCodec.Seal(new SyncBlobHeaderModel(SyncCategory.Session, 9, removedKeys.DeviceId, desktop.Head().DataKeyId), SyncEngineNetwork.Payload("piège"), dataKey, removedKeys.SigningPrivate);
        await _network.Drive.CreateAsync(SyncContentKeys.FileNameOf(dataKey, SyncCategory.Session), forged, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => tower.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token));

        Assert.Equal(SyncMessages.UnknownDevice, exception.Message);
    }

    [Fact]
    public async Task DownloadAsync_WhenBlobUsesPreviousDataKey_ThenStaleKeyAlert()
    {
        var (desktop, laptop) = await PairAsync();
        var tower = await _network.PairedAsync(desktop, "TOUR");
        var oldKey = desktop.CurrentDataKey();
        var oldKeyId = desktop.Head().DataKeyId;
        await desktop.Engine.RemoveDeviceAsync(tower.Id, _ => null, _network.Token);
        var forged = SyncBlobCodec.Seal(new SyncBlobHeaderModel(SyncCategory.Session, 9, laptop.Id, oldKeyId), SyncEngineNetwork.Payload("ancienne"), oldKey, laptop.DeviceKeys.SigningPrivate);
        await _network.Drive.CreateAsync(SyncContentKeys.FileNameOf(desktop.CurrentDataKey(), SyncCategory.Session), forged, _network.Token);

        await Assert.ThrowsAsync<SyncStaleKeyException>(() => desktop.Engine.DownloadAsync(SyncCategory.Session, null, 0, _network.Token));
    }

    [Fact]
    public async Task DownloadAcceptedAsync_WhenSameVersionAndBlob_ThenPayloadReturned()
    {
        var (desktop, laptop) = await PairAsync();
        var upload = await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);

        var received = await laptop.Engine.DownloadAcceptedAsync(SyncCategory.Session, Accepted(3, upload.Blob), 0, _network.Token);

        Assert.Equal(("session", 3L, upload.Blob), (Encoding.UTF8.GetString(received!.Payload), received.Version, received.Blob));
    }

    [Fact]
    public async Task DownloadAcceptedAsync_WhenSameVersionWithOtherBlob_ThenConcurrentVersion()
    {
        var (desktop, laptop) = await PairAsync();
        await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.DownloadAcceptedAsync(SyncCategory.Session, Accepted(3, SyncHex.Hash([1])), 0, _network.Token));

        Assert.Equal(SyncMessages.ConcurrentVersion, exception.Message);
    }

    [Fact]
    public async Task DownloadAcceptedAsync_WhenDriveOlderThanAccepted_ThenRollback()
    {
        var (desktop, laptop) = await PairAsync();
        var upload = await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.DownloadAcceptedAsync(SyncCategory.Session, Accepted(4, upload.Blob), 0, _network.Token));

        Assert.Equal(SyncMessages.Rollback, exception.Message);
    }

    [Fact]
    public async Task DownloadAcceptedAsync_WhenDriveNewerThanAccepted_ThenNothing()
    {
        var (desktop, laptop) = await PairAsync();
        var upload = await desktop.Engine.UploadAsync(SyncCategory.Session, SyncEngineNetwork.Payload("session"), 3, _network.Token);

        var received = await laptop.Engine.DownloadAcceptedAsync(SyncCategory.Session, Accepted(2, upload.Blob), 0, _network.Token);

        Assert.Null(received);
    }

    [Fact]
    public async Task DownloadAcceptedAsync_WhenAcceptedBlobSignedByRemovedPc_ThenUnknownDevice()
    {
        var (desktop, laptop) = await PairAsync();
        var tower = await _network.PairedAsync(desktop, "TOUR");
        var removedKeys = laptop.DeviceKeys;
        await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);
        await tower.Engine.RefreshRegistryAsync(_network.Token);
        var dataKey = desktop.CurrentDataKey();
        var forged = SyncBlobCodec.Seal(new SyncBlobHeaderModel(SyncCategory.Session, 9, removedKeys.DeviceId, desktop.Head().DataKeyId), SyncEngineNetwork.Payload("piège"), dataKey, removedKeys.SigningPrivate);
        await _network.Drive.CreateAsync(SyncContentKeys.FileNameOf(dataKey, SyncCategory.Session), forged, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => tower.Engine.DownloadAcceptedAsync(SyncCategory.Session, Accepted(9, SyncHex.Hash(forged)), 0, _network.Token));

        Assert.Equal(SyncMessages.UnknownDevice, exception.Message);
    }

    private async Task<(SyncEngineTestPc Desktop, SyncEngineTestPc Laptop)> PairAsync()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        await desktop.Engine.RefreshRegistryAsync(_network.Token);
        return (desktop, laptop);
    }

    private static SyncAcceptedModel Accepted(long version, string blob) =>
        new(version, SyncHex.Hash([0]), blob, SyncKeys.NewId(), SyncEngineNetwork.Start);

    public void Dispose() => _network.Dispose();
}
