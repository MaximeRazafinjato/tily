using System.Security.Cryptography;
using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEnginePairingTests : IDisposable
{
    private readonly SyncEngineNetwork _network = new();

    [Fact]
    public async Task PairAsync_WhenConfirmed_ThenBothPcsListTheNewPcWithTheSameFingerprint()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");
        var session = desktop.Engine.StartPairing();
        var join = await laptop.Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);

        var request = await desktop.Engine.PollDepositAsync(session, _network.Token);
        await desktop.Engine.ConfirmPairingAsync(session, request!, true, new Dictionary<SyncCategory, long>(), _network.Token);
        var result = await laptop.Engine.PollReplyAsync(join, _network.Token);
        var desktopView = await desktop.Engine.RefreshRegistryAsync(_network.Token);
        var laptopView = await laptop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal(("PORTABLE", join.Fingerprint), (request!.Name, request.Fingerprint));
        Assert.Equal(desktop.Engine.GenesisHash(), result!.Genesis);
        Assert.Equal(join.Fingerprint, desktopView.Devices.Single(device => device.Name == "PORTABLE").Fingerprint);
        Assert.Equal(new[] { "PC-BUREAU", "PORTABLE" }, laptopView.Devices.Select(device => device.Name));
        Assert.Equal(SyncJoinMethod.Code, laptopView.Devices.Single(device => device.Current).Method);
    }

    [Fact]
    public async Task PollReplyAsync_WhenPaired_ThenAnnouncedHeadsReturned()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");

        var result = await _network.PairAsync(desktop, laptop, new Dictionary<SyncCategory, long> { [SyncCategory.Session] = 12 });

        Assert.Equal(12, result!.Heads[SyncCategory.Session]);
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenPcAddedElsewhere_ThenReportedOnceWithCodeMethod()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        await _network.PairedAsync(desktop, "TOUR");

        var first = await laptop.Engine.RefreshRegistryAsync(_network.Token);
        var second = await laptop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal(("TOUR", SyncJoinMethod.Code), (first.Added.Single().Name, first.Added.Single().Method));
        Assert.Empty(second.Added);
    }

    [Fact]
    public async Task PollDepositAsync_WhenOtherCodeUsed_ThenNothingFound()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");
        var session = desktop.Engine.StartPairing();
        await laptop.Engine.DepositAsync(SyncPairingCode.New(), "PORTABLE", _network.Token);

        var request = await desktop.Engine.PollDepositAsync(session, _network.Token);

        Assert.Null(request);
    }

    [Fact]
    public async Task PollDepositAsync_WhenDriveUnreachable_ThenNetworkErrorAndCodeStillUsable()
    {
        var (activated, _) = await _network.ActivatedAsync("PC-BUREAU");
        var unreachable = true;
        var desktop = _network.Restarted(activated, new InterceptingSyncStore(_network.Drive) { FailsReading = _ => unreachable });
        var session = desktop.Engine.StartPairing();
        await _network.Pc("PORTABLE").Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.PollDepositAsync(session, _network.Token));
        unreachable = false;
        var request = await desktop.Engine.PollDepositAsync(session, _network.Token);

        Assert.Equal((InterceptingSyncStore.UnavailableMessage, "PORTABLE"), (exception.Message, request?.Name));
    }

    [Fact]
    public async Task PollDepositAsync_WhenMacForged_ThenInvalidCodeAndDepositDeleted()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var session = desktop.Engine.StartPairing();
        await _network.Pc("PORTABLE").Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);
        var depositName = SyncPairingCode.Derive(session.Code).DepositName;
        var original = await _network.FileNamedAsync(depositName);
        var deposit = SyncJson.Read<SyncPairingDepositModel>((await _network.Drive.ReadAsync(original, SyncEngine.MaxPairingBytes, _network.Token))!);
        await _network.Drive.DeleteAsync(original.Id, _network.Token);
        await _network.Drive.CreateAsync(depositName, SyncJson.Write(deposit with { Mac = Convert.ToBase64String(new byte[32]) }), _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.PollDepositAsync(session, _network.Token));

        Assert.Equal(SyncMessages.InvalidPairingCode, exception.Message);
        Assert.DoesNotContain(await _network.FilesAsync(), file => file.Name == depositName);
    }

    [Fact]
    public async Task PollDepositAsync_WhenMacValidButDepotSignatureForged_ThenInvalidCodeAndDepositDeleted()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var session = desktop.Engine.StartPairing();
        await _network.Pc("PORTABLE").Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);
        var deposit = await TakeDepositAsync(session.Code);
        var forged = deposit with { Signature = Convert.ToBase64String(SyncSignature.Sign(SyncKeys.NewSigning().PrivateKey, SyncSigned.Depot, DepositSigned(deposit))) };
        await PutDepositAsync(session.Code, forged);

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.PollDepositAsync(session, _network.Token));

        Assert.Equal(SyncMessages.InvalidPairingCode, exception.Message);
        Assert.DoesNotContain(await _network.FilesAsync(), file => file.Name == SyncPairingCode.Derive(session.Code).DepositName);
    }

    [Fact]
    public async Task PollDepositAsync_WhenDepositReusesKeysOfAMember_ThenInvalidCodeAndDepositDeleted()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        var session = desktop.Engine.StartPairing();
        await _network.Pc("INTRUS").Engine.DepositAsync(session.Code, "INTRUS", _network.Token);
        var deposit = await TakeDepositAsync(session.Code);
        var member = laptop.DeviceKeys;
        var reused = deposit with
        {
            SigningKey = Convert.ToBase64String(SyncKeys.PublicKeyOf(member.SigningPrivate, SyncKeyUse.Signing)),
            ExchangeKey = Convert.ToBase64String(SyncKeys.PublicKeyOf(member.ExchangePrivate, SyncKeyUse.Exchange))
        };
        await PutDepositAsync(session.Code, reused with { Signature = Convert.ToBase64String(SyncSignature.Sign(member.SigningPrivate, SyncSigned.Depot, DepositSigned(reused))) });

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.PollDepositAsync(session, _network.Token));

        Assert.Equal(SyncMessages.InvalidPairingCode, exception.Message);
        Assert.DoesNotContain(await _network.FilesAsync(), file => file.Name == SyncPairingCode.Derive(session.Code).DepositName);
    }

    [Fact]
    public async Task PollDepositAsync_WhenCodeExpired_ThenExpired()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var session = desktop.Engine.StartPairing();
        await _network.Pc("PORTABLE").Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);
        _network.Time.Advance(SyncEngine.PairingLifetime + TimeSpan.FromSeconds(1));

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.PollDepositAsync(session, _network.Token));

        Assert.Equal(SyncMessages.ExpiredPairingCode, exception.Message);
    }

    [Fact]
    public async Task PollDepositAsync_WhenCodeAlreadyUsedByAValidDeposit_ThenLaterDepositIgnored()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var session = desktop.Engine.StartPairing();
        await _network.Pc("PORTABLE").Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);
        await desktop.Engine.PollDepositAsync(session, _network.Token);
        await _network.Pc("INTRUS").Engine.DepositAsync(session.Code, "INTRUS", _network.Token);

        var second = await desktop.Engine.PollDepositAsync(session, _network.Token);

        Assert.Null(second);
    }

    [Fact]
    public async Task PollDepositAsync_WhenNameAlreadyUsedIgnoringCase_ThenDuplicateName()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var session = desktop.Engine.StartPairing();
        await _network.Pc("pc-bureau").Engine.DepositAsync(session.Code, "pc-bureau", _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.PollDepositAsync(session, _network.Token));

        Assert.Equal(SyncMessages.DuplicateDeviceName, exception.Message);
    }

    [Fact]
    public async Task ConfirmPairingAsync_WhenRefused_ThenNoReplyAndRegistryUnchanged()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");
        var session = desktop.Engine.StartPairing();
        var join = await laptop.Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);
        var request = await desktop.Engine.PollDepositAsync(session, _network.Token);

        await desktop.Engine.ConfirmPairingAsync(session, request!, false, new Dictionary<SyncCategory, long>(), _network.Token);
        var result = await laptop.Engine.PollReplyAsync(join, _network.Token);

        Assert.Null(result);
        Assert.Single((await _network.RegistryAsync()).Entries);
    }

    [Fact]
    public async Task PollReplyAsync_WhenReplyMacForged_ThenIgnored()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");
        var session = desktop.Engine.StartPairing();
        var join = await laptop.Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);
        var registry = await _network.RegistryAsync();
        var forged = new SyncPairingReplyModel
        {
            Format = 1,
            RegistrySequence = 0,
            RegistryHead = SyncRegistryChain.HashOf(registry.Entries[0]),
            Heads = new Dictionary<string, long>(),
            Mac = Convert.ToBase64String(new byte[32])
        };
        await _network.Drive.CreateAsync(SyncPairingCode.Derive(session.Code).ReplyName, SyncJson.Write(forged), _network.Token);

        var result = await laptop.Engine.PollReplyAsync(join, _network.Token);

        Assert.Null(result);
        Assert.False(laptop.Keys.Exists);
    }

    [Fact]
    public async Task CancelPairingAsync_WhenDepositPending_ThenDepositDeleted()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");
        var session = desktop.Engine.StartPairing();
        await laptop.Engine.DepositAsync(session.Code, "PORTABLE", _network.Token);

        await laptop.Engine.CancelPairingAsync(_network.Token);

        Assert.DoesNotContain(await _network.FilesAsync(), file => file.Name == SyncPairingCode.Derive(session.Code).DepositName);
    }

    private async Task<SyncPairingDepositModel> TakeDepositAsync(string code)
    {
        var file = await _network.FileNamedAsync(SyncPairingCode.Derive(code).DepositName);
        var deposit = SyncJson.Read<SyncPairingDepositModel>((await _network.Drive.ReadAsync(file, SyncEngine.MaxPairingBytes, _network.Token))!);
        await _network.Drive.DeleteAsync(file.Id, _network.Token);
        return deposit;
    }

    private async Task PutDepositAsync(string code, SyncPairingDepositModel deposit)
    {
        var keys = SyncPairingCode.Derive(code);
        var mac = HMACSHA256.HashData(keys.MacKey, SyncCanonical.Encode(Utf8(deposit.Name), Utf8(deposit.SigningKey), Utf8(deposit.ExchangeKey), Utf8(deposit.Nonce), Utf8(deposit.Signature)));
        await _network.Drive.CreateAsync(keys.DepositName, SyncJson.Write(deposit with { Mac = Convert.ToBase64String(mac) }), _network.Token);
    }

    private static byte[] DepositSigned(SyncPairingDepositModel deposit) =>
        SyncCanonical.Encode(Utf8(deposit.Name), Utf8(deposit.SigningKey), Utf8(deposit.ExchangeKey), Utf8(deposit.Nonce));

    private static byte[] Utf8(string value) => Encoding.UTF8.GetBytes(value);

    public void Dispose() => _network.Dispose();
}
