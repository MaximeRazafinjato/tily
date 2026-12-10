using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEngineNoticeTests : IDisposable
{
    private readonly SyncEngineNetwork _network = new();

    [Fact]
    public async Task RefreshRegistryAsync_WhenRenamedBeforeTheNewPcWasReported_ThenNewPcStillReported()
    {
        var (desktop, laptop) = await PairAsync();
        await _network.PairedAsync(laptop, "TOUR");
        await desktop.Engine.RenameAsync("BUREAU-2", _network.Token);

        var update = await desktop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal(("TOUR", SyncJoinMethod.Code), (update.Added.Single().Name, update.Added.Single().Method));
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenRestartedAfterADepositPollBeforeTheNewPcWasReported_ThenNewPcStillReported()
    {
        var (desktop, laptop) = await PairAsync();
        await _network.PairedAsync(laptop, "TOUR");
        var session = desktop.Engine.StartPairing();
        await _network.Pc("NOUVEAU").Engine.DepositAsync(session.Code, "NOUVEAU", _network.Token);
        await desktop.Engine.PollDepositAsync(session, _network.Token);

        var update = await _network.Restarted(desktop).Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal("TOUR", update.Added.Single().Name);
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenNewPcReported_ThenNotReportedAgainAfterARestart()
    {
        var (desktop, laptop) = await PairAsync();
        await _network.PairedAsync(laptop, "TOUR");
        await desktop.Engine.RefreshRegistryAsync(_network.Token);

        var update = await _network.Restarted(desktop).Engine.RefreshRegistryAsync(_network.Token);

        Assert.Empty(update.Added);
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenThisPcPairedTheNewPc_ThenNotReported()
    {
        var (desktop, _) = await PairAsync();
        await _network.PairedAsync(desktop, "TOUR");

        var update = await desktop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Empty(update.Added);
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenJoinedBeforeThisPcRotated_ThenJoinedPcStillReported()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        var intruder = _network.Pc("INTRUS");
        var review = await intruder.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token);
        await intruder.Engine.CompleteJoinAsync(review, "INTRUS", _network.Token);
        await desktop.Engine.RenewRecoveryKeyAsync(_ => null, _network.Token);

        var update = await desktop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal(("INTRUS", SyncJoinMethod.Recovery), (update.Added.Single().Name, update.Added.Single().Method));
    }

    private async Task<(SyncEngineTestPc Desktop, SyncEngineTestPc Laptop)> PairAsync()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        await desktop.Engine.RefreshRegistryAsync(_network.Token);
        return (desktop, laptop);
    }

    public void Dispose() => _network.Dispose();
}
