using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorRotationTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task RotateAsync_WhenAnotherPcRemoved_ThenNextSendFindsNothingToSend()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();

        await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, export, _network.Token), _network.Token);

        var result = await desktop.SendAsync();
        Assert.Equal((0, 0), (result.Sent.Count, result.Conflicts.Count));
    }

    [Fact]
    public async Task RotateAsync_WhenAnotherPcRemoved_ThenAcceptedVersionsFollowResealedContent()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();

        var rotation = await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, export, _network.Token), _network.Token);

        var sync = desktop.Settings.Load();
        Assert.All(rotation.Categories, rotated => Assert.Equal((rotated.Version, rotated.Blob), (sync.AcceptedFor(rotated.Category)!.Version, sync.AcceptedFor(rotated.Category)!.Blob)));
    }

    [Fact]
    public async Task RotateAsync_WhenAddressesResealed_ThenRemainingPcReceivesThemWithTheNewSession()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        var tablet = _network.Wrap(await _network.Engines.PairedAsync(desktop.Pc, "TABLETTE"), categories);
        await desktop.SendAsync();
        await tablet.ReceiveAsync();

        await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, export, _network.Token), _network.Token);

        var fetched = await tablet.FetchAsync();
        Assert.Equal((0, true), (fetched.Warnings.Count, fetched.Pending!.Received.ContainsKey(SyncCategory.Addresses)));
    }

    [Fact]
    public async Task RotateAsync_WhenAddressesNotCheckedOnRotatingPc_ThenResealedAddressesFollowTheNewSession()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync();
        var tablet = _network.Wrap(await _network.Engines.PairedAsync(desktop.Pc, "TABLETTE"), categories);
        laptop.SetCategories(categories);
        await laptop.SendAsync();
        await desktop.ReceiveAsync();
        await tablet.ReceiveAsync();

        await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RenewRecoveryKeyAsync(export, _network.Token), _network.Token);

        var fetched = await tablet.FetchAsync();
        Assert.Equal((0, true), (fetched.Warnings.Count, fetched.Pending!.Received.ContainsKey(SyncCategory.Addresses)));
    }

    [Fact]
    public async Task RotateAsync_WhenAddressesChangedLocallyOnRotatingPc_ThenResealedAddressesFollowTheNewSession()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        var tablet = _network.Wrap(await _network.Engines.PairedAsync(desktop.Pc, "TABLETTE"), categories);
        await laptop.SendAsync();
        await desktop.ReceiveAsync();
        await tablet.ReceiveAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Browsing(desktop.ReadSession(), "https://docs.example.com/locale"));

        await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RenewRecoveryKeyAsync(export, _network.Token), _network.Token);

        var fetched = await tablet.FetchAsync();
        Assert.Equal((0, true), (fetched.Warnings.Count, fetched.Pending!.Received.ContainsKey(SyncCategory.Addresses)));
    }

    [Fact]
    public async Task RotateAsync_WhenThisPcBehindOnSession_ThenDependentsNotResealedFromLocalExport()
    {
        var (desktop, laptop, _) = await SessionFromTabletAddressesFromLaptopAsync();

        var rotation = await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, export, _network.Token), _network.Token);

        Assert.Equal((true, false), (rotation.Deleted.Contains(SyncCategory.Addresses), rotation.Categories.Any(rotated => rotated.Category == SyncCategory.Addresses)));
    }

    [Fact]
    public async Task RotateAsync_WhenThisPcUpToDateOnSession_ThenDependentsResealedFromLocalExport()
    {
        var (desktop, laptop, _) = await SessionFromTabletAddressesFromLaptopAsync();
        await desktop.ReceiveAsync();

        var rotation = await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, export, _network.Token), _network.Token);

        Assert.Contains(rotation.Categories, rotated => rotated is { Category: SyncCategory.Addresses, FromLocalExport: true });
    }

    private async Task<(SyncCoordinatorTestPc Desktop, SyncCoordinatorTestPc Laptop, SyncCoordinatorTestPc Tablet)> SessionFromTabletAddressesFromLaptopAsync()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        var tablet = _network.Wrap(await _network.Engines.PairedAsync(desktop.Pc, "TABLETTE"));
        await laptop.SendAsync();
        await desktop.ReceiveAsync();
        await tablet.ReceiveAsync();
        tablet.WriteSession(SyncCoordinatorSendTests.Renamed(tablet.ReadSession(), "Renommé sur la tablette"));
        await tablet.SendAsync();
        return (desktop, laptop, tablet);
    }

    [Fact]
    public async Task RotateAsync_WhenThisPcRemoved_ThenSettingsLeftUntouched()
    {
        var (desktop, _) = await _network.PairAsync();
        await desktop.SendAsync();
        var before = desktop.Settings.Load().AcceptedFor(SyncCategory.Session);

        await desktop.Coordinator.RotateAsync(desktop.Local, export => desktop.Pc.Engine.RemoveDeviceAsync(desktop.Pc.Id, export, _network.Token), _network.Token);

        Assert.Equal(before, desktop.Settings.Load().AcceptedFor(SyncCategory.Session));
    }

    [Fact]
    public async Task SendAsync_WhenAnotherPcRemovedItself_ThenContentResealedWithoutConflictAndReadableByANewPc()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        await laptop.Coordinator.RotateAsync(laptop.Local, export => laptop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, export, _network.Token), _network.Token);

        var sent = await desktop.SendAsync();
        var tower = _network.Wrap(await _network.Engines.PairedAsync(desktop.Pc, "TOUR"));
        var fetched = await tower.FetchAsync();

        Assert.Equal((0, 0, true), (sent.Sent.Count, sent.Conflicts.Count, fetched.Pending?.Received.ContainsKey(SyncCategory.Session)));
    }

    [Fact]
    public async Task FetchAsync_WhenAnotherPcRemovedItself_ThenRemainingPcReceivesTheResealedSessionWithItsAddresses()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        var tablet = _network.Wrap(await _network.Engines.PairedAsync(desktop.Pc, "TABLETTE"), categories);
        await desktop.SendAsync();
        await tablet.ReceiveAsync();
        await laptop.ReceiveAsync();
        await laptop.Coordinator.RotateAsync(laptop.Local, export => laptop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, export, _network.Token), _network.Token);

        await desktop.FetchAsync();
        var fetched = await tablet.FetchAsync();

        Assert.Equal((0, true), (fetched.Warnings.Count, fetched.Pending!.Received.ContainsKey(SyncCategory.Addresses)));
    }

    [Fact]
    public async Task RepublishAsync_WhenDriveEmptied_ThenNextSendFindsNothingToSend()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, _) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await _network.Engines.Drive.DeleteAllAsync(_network.Token);

        await desktop.Coordinator.RepublishAsync(desktop.Local, _network.Token);

        var result = await desktop.SendAsync();
        Assert.Equal((0, 0), (result.Sent.Count, result.Conflicts.Count));
    }

    [Fact]
    public async Task RepublishAsync_WhenDriveEmptied_ThenOtherPcReceivesAddressesWithTheRepublishedSession()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        await _network.Engines.Drive.DeleteAllAsync(_network.Token);

        await desktop.Coordinator.RepublishAsync(desktop.Local, _network.Token);

        var fetched = await laptop.FetchAsync();
        Assert.Equal((0, true), (fetched.Warnings.Count, fetched.Pending!.Received.ContainsKey(SyncCategory.Addresses)));
    }

    public void Dispose() => _network.Dispose();
}
