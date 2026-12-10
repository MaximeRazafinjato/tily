using System.Text;
using Tily.Core.Settings;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;
using Tily.Core.Tests.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync;

public sealed class SyncCoordinatorRefusalTests : IDisposable
{
    private readonly SyncCoordinatorNetwork _network = new();

    [Fact]
    public async Task FetchAsync_WhenSignedSessionCarriesOwner_ThenSessionRefusedAndPreferencesKept()
    {
        var (desktop, laptop) = await _network.PairAsync(SyncCategoriesModel.Default with { Shortcuts = false });
        await desktop.SendAsync();
        await laptop.ReceiveAsync();
        var appearance = new AppearanceSettingsRepository(desktop.Directory);
        appearance.Save(appearance.Load() with { FontSize = 18 });
        await desktop.SendAsync();
        var forged = SyncSessionFixture.Json(workspace: """, "owner": "claude" """);
        await desktop.Pc.Engine.UploadAsync(SyncCategory.Session, Encoding.UTF8.GetBytes(forged), 5, _network.Token);

        var fetched = await laptop.FetchAsync();

        Assert.Equal(
            (null, "Preferences", true),
            (fetched.Pending!.Session, string.Join(",", fetched.Pending.Received.Keys), fetched.Warnings.Contains(SyncCoordinatorMessages.Refused(SyncCategory.Session, SyncMessages.Invalid))));
    }

    [Fact]
    public async Task FetchAsync_WhenSignedShortcutsBindUnknownCommand_ThenShortcutsRefusedAndSessionKept()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        var shortcuts = """{ "format": 1, "leader": null, "leaderTimeoutSeconds": null, "bindings": { "commande.inconnue": { "direct": "Ctrl+K", "leader": null } } }""";
        await desktop.Pc.Engine.UploadAsync(SyncCategory.Shortcuts, Encoding.UTF8.GetBytes(shortcuts), 5, _network.Token);

        var fetched = await laptop.FetchAsync();

        var label = SyncCoordinatorMessages.LabelOf(SyncCategory.Shortcuts);
        Assert.Equal(
            ("Preferences,Session", true),
            (string.Join(",", fetched.Pending!.Received.Keys), fetched.Warnings.Any(warning => warning.StartsWith(label, StringComparison.Ordinal))));
    }

    [Fact]
    public async Task SendAsync_WhenThisPcRemoved_ThenRefusedAndNoLocalFileChanged()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, _ => null, _network.Token);
        var before = OutsideSync(laptop);

        await Assert.ThrowsAsync<SyncRemoteStateException>(() => laptop.SendAsync());

        Assert.Equal(before, OutsideSync(laptop));
    }

    [Fact]
    public async Task FetchAsync_WhenThisPcRemoved_ThenNothingPendingAndNoLocalFileChanged()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        await desktop.Pc.Engine.RemoveDeviceAsync(laptop.Pc.Id, _ => null, _network.Token);
        var before = OutsideSync(laptop);

        var fetched = await laptop.FetchAsync();

        Assert.Equal((null, true, before), (fetched.Pending, fetched.Registry.ThisDeviceRemoved, OutsideSync(laptop)));
    }

    [Fact]
    public async Task Apply_WhenGenesisMissing_ThenRefusedAndNoLocalFileChanged()
    {
        var (desktop, laptop) = await _network.PairAsync();
        await desktop.SendAsync();
        var pending = (await laptop.FetchAsync()).Pending!;
        laptop.Settings.Save(laptop.Settings.Load() with { Genesis = null });
        var before = OutsideSync(laptop);

        var exception = Assert.Throws<SyncException>(() => laptop.Coordinator.Apply(pending, false, 1));

        Assert.Equal((SyncCoordinatorMessages.MissingGenesis, before), (exception.Message, OutsideSync(laptop)));
    }

    [Theory]
    [InlineData(@"..\..\session")]
    [InlineData("20261210-090000-000")]
    [InlineData("")]
    public async Task Restore_WhenBackupIdInvalidOrUnknown_ThenRefusedAndNoLocalFileChanged(string backupId)
    {
        var (_, laptop) = await _network.PairAsync();
        var before = OutsideSync(laptop);

        Assert.Throws<SyncException>(() => laptop.Coordinator.Restore(backupId));

        Assert.Equal(before, OutsideSync(laptop));
    }

    private static string OutsideSync(SyncCoordinatorTestPc pc) =>
        string.Join(
            "\n",
            pc.Hashes(path => !path.StartsWith(SyncLocalDirectory.Name + Path.DirectorySeparatorChar, StringComparison.Ordinal))
                .OrderBy(entry => entry.Key, StringComparer.Ordinal)
                .Select(entry => $"{entry.Key}={entry.Value}"));

    public void Dispose() => _network.Dispose();
}
