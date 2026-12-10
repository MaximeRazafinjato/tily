using System.Text;
using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Tests.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorReceiveTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task FetchAsync_WhenOtherPcSent_ThenPreviewNamesEmitterAndCategories()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();

        var fetched = await laptop.FetchAsync();

        var preview = fetched.Pending!.Preview;
        Assert.Equal("BUREAU : preferences, shortcuts, session", $"{preview.From.Name} : {string.Join(", ", preview.Categories.Select(category => category.Category))}");
    }

    [Fact]
    public async Task FetchAsync_WhenCalled_ThenNoFileOutsideSyncStateWritten()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await laptop.FetchAsync();
        var before = laptop.Hashes();

        await laptop.FetchAsync();

        Assert.Equal(before, laptop.Hashes());
    }

    [Fact]
    public async Task FetchAsync_WhenNothingNew_ThenNoPending()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await laptop.ReceiveAsync();

        var fetched = await laptop.FetchAsync();

        Assert.Null(fetched.Pending);
    }

    [Fact]
    public async Task FetchAsync_WhenCategoryUncheckedHere_ThenNotReceived()
    {
        var (desktop, laptop) = await _network.PairAsync();
        laptop.SetCategories(SyncCategoriesModel.Default with { Preferences = false });
        await desktop.SendAsync();

        var fetched = await laptop.FetchAsync();

        Assert.False(fetched.Pending!.Received.ContainsKey(SyncCategory.Preferences));
    }

    [Fact]
    public async Task FetchAsync_WhenAddressesForAnotherSessionVersion_ThenIgnoredWithWarning()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        var addresses = new SyncAddressesPayloadModel { Format = 1, SessionVersion = 99, Urls = new Dictionary<string, string>() };
        await desktop.Pc.Engine.UploadAsync(SyncCategory.Addresses, SyncJson.Write(addresses), 5, _network.Token);

        var fetched = await laptop.FetchAsync();

        Assert.Equal((null, true), (fetched.Pending, fetched.Warnings.Contains(SyncSessionMessages.OtherVersionAddresses)));
    }

    [Fact]
    public async Task FetchAsync_WhenOnlyAddressChangedOnSameSession_ThenAppliedToLocalSessionWithPendingUrl()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        var localIds = laptop.ReadSession().Workspaces.Select(workspace => workspace.Id).ToList();
        desktop.WriteSession(SyncCoordinatorSendTests.Browsing(SyncSessionFixture.Local(), "https://docs.example.com/autre"));
        await desktop.SendAsync();

        var application = laptop.Coordinator.Apply((await laptop.FetchAsync()).Pending!, false, 2);

        var pending = laptop.Settings.Load().PendingUrls;
        Assert.Equal((string.Join(",", localIds), true), (string.Join(",", application.Session!.Workspaces.Select(workspace => workspace.Id)), pending.Values.Contains("https://docs.example.com/autre")));
    }

    [Fact]
    public async Task FetchAsync_WhenRepublishedFromLocalExport_ThenAddressesFollowRepublishedSession()
    {
        var categories = SyncCategoriesModel.Default with { Addresses = true };
        var (desktop, laptop) = await _network.PairAsync(categories);
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        await _network.Engines.Drive.DeleteAllAsync(_network.Token);
        var sync = desktop.Settings.Load();
        var accepted = SyncCategories.All.Where(category => sync.AcceptedFor(category) is not null).ToDictionary(category => category, category => sync.AcceptedFor(category)!.Version);

        await desktop.Pc.Engine.RepublishAsync(category => desktop.Coordinator.LocalExport(category, desktop.Local), accepted, _network.Token);

        var fetched = await laptop.FetchAsync();
        Assert.Equal((0, true), (fetched.Warnings.Count, fetched.Pending!.Received.ContainsKey(SyncCategory.Addresses)));
    }

    [Fact]
    public async Task FetchAsync_WhenContentSignedByRemovedPc_ThenRefusedWithWarning()
    {
        var (desktop, laptop) = await _network.PairAsync();
        var intruder = await _network.Engines.PairedAsync(desktop.Pc, "RETIRE");
        var intruderKeys = intruder.DeviceKeys;
        await desktop.Pc.Engine.RemoveDeviceAsync(intruderKeys.DeviceId, _ => null, _network.Token);
        var dataKey = desktop.Pc.CurrentDataKey();
        var header = new SyncBlobHeaderModel(SyncCategory.Session, 50, intruderKeys.DeviceId, desktop.Pc.Head().DataKeyId);
        var forged = SyncBlobCodec.Seal(header, Encoding.UTF8.GetBytes(SyncSessionFixture.Json()), dataKey, intruderKeys.SigningPrivate);
        await _network.Engines.Drive.CreateAsync(SyncContentKeys.FileNameOf(dataKey, SyncCategory.Session), forged, _network.Token);

        var fetched = await laptop.FetchAsync();

        Assert.Equal((null, SyncCoordinatorMessages.Refused(SyncCategory.Session, SyncMessages.UnknownDevice)), (fetched.Pending, fetched.Warnings.Single()));
    }

    [Fact]
    public async Task FetchAsync_WhenBlobUsesPreviousDataKey_ThenStaleKeyAlertRecorded()
    {
        var (desktop, laptop) = await _network.PairAsync();
        var previousKey = desktop.Pc.CurrentDataKey();
        var previousKeyId = desktop.Pc.Head().DataKeyId;
        await desktop.Pc.Engine.RenewRecoveryKeyAsync(_ => null, _network.Token);
        var header = new SyncBlobHeaderModel(SyncCategory.Session, 9, desktop.Pc.Id, previousKeyId);
        var stale = SyncBlobCodec.Seal(header, Encoding.UTF8.GetBytes(SyncSessionFixture.Json()), previousKey, desktop.Pc.DeviceKeys.SigningPrivate);
        await _network.Engines.Drive.CreateAsync(SyncContentKeys.FileNameOf(desktop.Pc.CurrentDataKey(), SyncCategory.Session), stale, _network.Token);

        var fetched = await laptop.FetchAsync();

        Assert.Equal((SyncAlertKind.StaleKey, SyncAlertKind.StaleKey), (fetched.Alerts.Single(), laptop.Settings.Load().Alerts.Single().Kind));
    }

    [Fact]
    public async Task FetchAsync_WhenBlobTampered_ThenRefusedAndSessionUntouched()
    {
        var (desktop, laptop) = await _network.PairAsync(SyncCategoriesModel.Default with { Preferences = false, Shortcuts = false });
        await desktop.SendAsync();
        var file = (await _network.Engines.FilesAsync()).Single(candidate => candidate.Name == SyncContentKeys.FileNameOf(desktop.Pc.CurrentDataKey(), SyncCategory.Session));
        var blob = (await _network.Engines.Drive.ReadAsync(file, 16 * 1024 * 1024, _network.Token))!;
        blob[70] ^= 1;
        await _network.Engines.Drive.DeleteAsync(file.Id, _network.Token);
        await _network.Engines.Drive.CreateAsync(file.Name, blob, _network.Token);
        var before = laptop.Hashes();

        var fetched = await laptop.FetchAsync();

        Assert.Equal((null, before[SyncBackupStore.SessionFileName]), (fetched.Pending, laptop.Hashes()[SyncBackupStore.SessionFileName]));
    }

    [Fact]
    public async Task FetchAsync_WhenLocalChangedSinceAccepted_ThenPreviewMentionsConflict()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        desktop.WriteSession(SyncCoordinatorSendTests.Renamed(SyncSessionFixture.Local(), "Client B"));
        await desktop.SendAsync();
        laptop.WriteSession(SyncCoordinatorSendTests.Renamed(laptop.ReadSession(), "Client C"));

        var fetched = await laptop.FetchAsync();

        Assert.Equal(["session"], fetched.Pending!.Preview.Conflicts);
    }

    [Fact]
    public async Task FetchAsync_WhenSecretsTypedAndRejected_ThenNoFileContainsThem()
    {
        var (desktop, _) = await _network.PairAsync();
        var stranger = _network.Wrap(_network.Engines.Pc("INCONNU"));
        const string passphrase = "girafe lointaine mange douze tartes violettes";
        const string recoveryKey = "ABCD-EFGH-JKMN-PQRS-TVWX-YZ01-2345-6789-ABCD-EFGH-JKMN-PQRS-TVWX-YZ01";
        const string code = "QRST-VWXY-Z012-3456";
        await Assert.ThrowsAnyAsync<SyncException>(() => stranger.Pc.Engine.PrepareJoinAsync(new(SyncJoinMethod.Passphrase, passphrase), _network.Token));
        await Assert.ThrowsAnyAsync<SyncException>(() => stranger.Pc.Engine.PrepareJoinAsync(new(SyncJoinMethod.Recovery, recoveryKey), _network.Token));
        await stranger.Pc.Engine.DepositAsync(code, "INCONNU", _network.Token);
        await stranger.Pc.Engine.CancelPairingAsync(_network.Token);

        var files = Directory.EnumerateFiles(stranger.Directory, "*", SearchOption.AllDirectories)
            .Concat(Directory.EnumerateFiles(desktop.Directory, "*", SearchOption.AllDirectories))
            .Concat(Directory.EnumerateFiles(_network.Engines.DriveDirectory, "*", SearchOption.AllDirectories));

        Assert.DoesNotContain(files, path => ContainsAny(File.ReadAllBytes(path), passphrase, recoveryKey, code, code.Replace("-", string.Empty), "girafe"));
    }

    private static bool ContainsAny(byte[] content, params string[] secrets) =>
        secrets.Any(secret => content.AsSpan().IndexOf(Encoding.UTF8.GetBytes(secret)) >= 0 || content.AsSpan().IndexOf(Encoding.Unicode.GetBytes(secret)) >= 0);

    public void Dispose() => _network.Dispose();
}
