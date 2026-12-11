using Tily.Core.Sync;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;
using Tily.Core.Tests.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorLocalTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task SetCategories_WhenNotesCheckedWithoutSession_ThenRefusedWithoutWriting()
    {
        var (desktop, _) = await _network.PairAsync();

        var exception = await Record.ExceptionAsync(() => Task.FromResult(desktop.Coordinator.SetCategories(new Dictionary<string, bool> { ["session"] = false, ["notes"] = true })));

        Assert.Equal((SyncCoordinator.DependentCategoryMessage, true), (exception?.Message, desktop.Settings.Load().Categories.Session));
    }

    [Fact]
    public async Task SetCategories_WhenUnknownCategory_ThenRefused()
    {
        var (desktop, _) = await _network.PairAsync();

        var exception = Record.Exception(() => desktop.Coordinator.SetCategories(new Dictionary<string, bool> { ["Session"] = true }));

        Assert.Equal(SyncCoordinator.UnknownCategoryMessage, exception?.Message);
    }

    [Fact]
    public async Task SetCategories_WhenTextCheckedWithSession_ThenSaved()
    {
        var (desktop, _) = await _network.PairAsync();

        desktop.Coordinator.SetCategories(new Dictionary<string, bool> { ["session"] = true, ["text"] = true, ["shortcuts"] = false });

        var categories = desktop.Settings.Load().Categories;
        Assert.Equal((true, false), (categories.Text, categories.Shortcuts));
    }

    [Fact]
    public async Task UseDeviceName_WhenDriveAlreadyInitialized_ThenDepositAnnouncesTheTypedName()
    {
        var (desktop, _) = await _network.Engines.ActivatedAsync("BUREAU");
        var laptop = _network.Wrap(_network.Engines.Pc("PORTABLE"));
        var session = desktop.Engine.StartPairing();

        laptop.Coordinator.UseDeviceName("PC-B");
        await laptop.Pc.Engine.DepositAsync(session.Code, laptop.Coordinator.Settings().DeviceName, _network.Token);
        var request = await desktop.Engine.PollDepositAsync(session, _network.Token);

        Assert.Equal("PC-B", request?.Name);
    }

    [Fact]
    public async Task UseDeviceName_WhenNameInvalid_ThenRefusedAndPreviousNameKept()
    {
        var (desktop, _) = await _network.PairAsync();
        var before = desktop.Settings.Load().DeviceName;

        var exception = Record.Exception(() => desktop.Coordinator.UseDeviceName("PC‮B"));

        Assert.Equal((SyncEngineMessages.InvalidDeviceName, before), (exception?.Message, desktop.Settings.Load().DeviceName));
    }

    [Fact]
    public async Task ObserveRegistry_WhenAnotherPcAddedAPc_ThenNoticeKeptUntilAcknowledged()
    {
        var (desktop, laptop) = await _network.PairAsync();
        var tablet = await _network.Engines.PairedAsync(laptop.Pc, "TABLETTE");

        var notices = desktop.Coordinator.ObserveRegistry(await desktop.Pc.Engine.RefreshRegistryAsync(_network.Token));

        Assert.Equal((tablet.Id, "TABLETTE", tablet.Id), (notices.Single().Id, notices.Single().Name, desktop.Settings.Load().DeviceNotices.Single().Id));
    }

    [Fact]
    public async Task ObserveRegistry_WhenThisPcPairedTheNewPc_ThenNoNotice()
    {
        var (desktop, _) = await _network.PairAsync();
        await _network.Engines.PairedAsync(desktop.Pc, "TABLETTE");

        var notices = desktop.Coordinator.ObserveRegistry(await desktop.Pc.Engine.RefreshRegistryAsync(_network.Token));

        Assert.Equal((0, 0), (notices.Count, desktop.Settings.Load().DeviceNotices.Count));
    }

    [Fact]
    public async Task AutomaticFingerprint_WhenNotesUnchecked_ThenNoteChangeIgnored()
    {
        var (desktop, _) = await _network.PairAsync();
        var session = SyncSessionFixture.Local();
        var before = desktop.Coordinator.AutomaticFingerprint(session);
        session.Workspaces[0].Note = "autre note";

        Assert.Equal(before, desktop.Coordinator.AutomaticFingerprint(session));
    }

    [Fact]
    public async Task AutomaticFingerprint_WhenNotesChecked_ThenNoteChangeDetected()
    {
        var (desktop, _) = await _network.PairAsync(SyncCategoriesModel.Default with { Notes = true });
        var session = SyncSessionFixture.Local();
        var before = desktop.Coordinator.AutomaticFingerprint(session);
        session.Workspaces[0].Note = "autre note";

        Assert.NotEqual(before, desktop.Coordinator.AutomaticFingerprint(session));
    }

    [Fact]
    public async Task AutomaticFingerprint_WhenOnlyPaneFolderChanges_ThenUnchanged()
    {
        var (desktop, _) = await _network.PairAsync();
        var session = SyncSessionFixture.Local();
        var before = desktop.Coordinator.AutomaticFingerprint(session);
        SyncSessionFixture.PanesOf(session).First().Path = @"D:\Code\autre";

        Assert.Equal(before, desktop.Coordinator.AutomaticFingerprint(session));
    }

    public void Dispose() => _network.Dispose();
}
