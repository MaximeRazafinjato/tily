using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Engine;

public sealed class SyncEngineJoinTests : IDisposable
{
    private const string Passphrase = "girafe velours tonnerre lanterne cerise boussole";
    private const string OtherPassphrase = "corail montagne fusain horloge prairie tambour";

    private readonly SyncEngineNetwork _network = new();

    [Fact]
    public async Task CompleteJoinAsync_WhenRecoveryKeyReviewed_ThenPairedAndAnnouncedToOtherPcs()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");

        var review = await laptop.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token);
        await laptop.Engine.CompleteJoinAsync(review, "PORTABLE", _network.Token);
        var announced = await desktop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal("PC-BUREAU", review.Devices.Single().Name);
        Assert.Equal(SyncRemoteStatus.Paired, (await laptop.Engine.InspectAsync(_network.Token)).Status);
        Assert.Equal(("PORTABLE", SyncJoinMethod.Recovery), (announced.Added.Single().Name, announced.Added.Single().Method));
    }

    [Fact]
    public async Task CompleteJoinAsync_WhenJoined_ThenContentReadable()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        await desktop.Engine.UploadAsync(SyncCategory.Preferences, SyncEngineNetwork.Payload("préférences"), 1, _network.Token);
        var laptop = _network.Pc("PORTABLE");

        var review = await laptop.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token);
        await laptop.Engine.CompleteJoinAsync(review, "PORTABLE", _network.Token);
        var received = await laptop.Engine.DownloadAsync(SyncCategory.Preferences, null, 0, _network.Token);

        Assert.Equal("préférences", System.Text.Encoding.UTF8.GetString(received!.Payload));
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenKeyringOfOneCandidateUnreachable_ThenNetworkErrorInsteadOfAnotherCandidate()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        var registry = await _network.FileNamedAsync(SyncDriveNames.Registry(0));
        await _network.Drive.CreateAsync(registry.Name, (await _network.Drive.ReadAsync(registry, SyncEngine.MaxRegistryBytes, _network.Token))!, _network.Token);
        var keyring = SyncDriveNames.Keyring(desktop.Registry.Load()!.HeadHash);
        var failures = 0;
        var laptop = _network.Pc("PORTABLE", new InterceptingSyncStore(_network.Drive) { FailsReading = file => file.Name == keyring && failures++ == 0 });

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token));

        Assert.Equal(InterceptingSyncStore.UnavailableMessage, exception.Message);
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenRecoveryKeyMistyped_ThenTypo()
    {
        var (_, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        var mistyped = (recoveryKey[0] == 'A' ? 'B' : 'A') + recoveryKey[1..];

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Pc("PORTABLE").Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, mistyped), _network.Token));

        Assert.Equal(SyncMessages.RecoveryKeyTypo, exception.Message);
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenAnotherRecoveryKey_ThenWrongRecoveryKey()
    {
        await _network.ActivatedAsync("PC-BUREAU");

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Pc("PORTABLE").Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, SyncSecrets.NewRecoveryKey()), _network.Token));

        Assert.Equal(SyncMessages.WrongRecoveryKey, exception.Message);
    }

    [Fact]
    public async Task CompleteJoinAsync_WhenPassphraseSet_ThenJoinsWithPassphraseMethod()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        await desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, _network.Token);
        var laptop = _network.Pc("PORTABLE");

        var review = await laptop.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Passphrase, Passphrase), _network.Token);
        await laptop.Engine.CompleteJoinAsync(review, "PORTABLE", _network.Token);
        var announced = await desktop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal(SyncJoinMethod.Passphrase, announced.Added.Single().Method);
        Assert.True(announced.PassphraseDefined);
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenNoPassphraseDefined_ThenNoPassphrase()
    {
        await _network.ActivatedAsync("PC-BUREAU");

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Pc("PORTABLE").Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Passphrase, Passphrase), _network.Token));

        Assert.Equal(SyncMessages.NoPassphrase, exception.Message);
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenPassphraseWrong_ThenWrongPassphrase()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        await desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Pc("PORTABLE").Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Passphrase, OtherPassphrase), _network.Token));

        Assert.Equal(SyncMessages.WrongPassphrase, exception.Message);
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenPassphraseChanged_ThenOldPassphraseRefused()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        await desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, _network.Token);
        await desktop.Engine.SetPassphraseAsync(OtherPassphrase, null, _ => null, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => _network.Pc("PORTABLE").Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Passphrase, Passphrase), _network.Token));

        Assert.Equal(SyncMessages.WrongPassphrase, exception.Message);
    }

    [Fact]
    public async Task SetPassphraseAsync_WhenPhraseAlreadyUsed_ThenReused()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        await desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, _network.Token);
        await desktop.Engine.SetPassphraseAsync(OtherPassphrase, null, _ => null, _network.Token);

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, _network.Token));

        Assert.Equal(SyncMessages.ReusedPassphrase, exception.Message);
    }

    [Fact]
    public async Task SetPassphraseAsync_WhenPhraseWeak_ThenRefusedBeforeAnyWrite()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var before = await _network.FilesAsync();

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.SetPassphraseAsync("MotDePasse2026!!", null, _ => null, _network.Token));

        Assert.StartsWith("Phrase secrète trop faible", exception.Message);
        Assert.Equal(before.Select(file => file.Id).Order(), (await _network.FilesAsync()).Select(file => file.Id).Order());
    }

    [Fact]
    public async Task SetPassphraseAsync_WhenPhraseContainsAccountEmail_ThenRefusedBeforeAnyWrite()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var before = await _network.FilesAsync();

        var exception = await Assert.ThrowsAsync<SyncException>(() => desktop.Engine.SetPassphraseAsync(
            "jean.dupont aime les longues randonnées en montagne", "jean.dupont@gmail.com", _ => null, _network.Token));

        Assert.Equal("Phrase secrète trop faible : elle contient votre adresse de courriel.", exception.Message);
        Assert.Equal(before.Select(file => file.Id).Order(), (await _network.FilesAsync()).Select(file => file.Id).Order());
    }

    [Fact]
    public async Task SetPassphraseAsync_WhenSet_ThenDataKeyRotatedAndOtherPcFollows()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        var before = desktop.Head().DataKeyId;

        await desktop.Engine.SetPassphraseAsync(Passphrase, null, _ => null, _network.Token);
        var update = await laptop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.NotEqual(before, desktop.Head().DataKeyId);
        Assert.True(update.Rotated);
        Assert.NotNull(laptop.CurrentDataKey());
    }

    [Fact]
    public async Task CompleteJoinAsync_WhenReviewExpired_ThenRefused()
    {
        var (_, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");
        var review = await laptop.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token);
        _network.Time.Advance(SyncEngine.PairingLifetime + TimeSpan.FromSeconds(1));

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.CompleteJoinAsync(review, "PORTABLE", _network.Token));

        Assert.Equal(SyncEngineMessages.JoinExpired, exception.Message);
    }

    [Fact]
    public async Task PrepareJoinAsync_WhenDevicesRemoved_ThenRemovalsListed()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        var rotation = await desktop.Engine.RemoveDeviceAsync(laptop.Id, _ => null, _network.Token);

        var review = await _network.Pc("TOUR").Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, rotation.RecoveryKey!), _network.Token);

        Assert.Equal("PORTABLE", review.Removals.Single().Name);
    }

    [Fact]
    public async Task RefreshRegistryAsync_WhenJoinProvedUnderKeyNotYetKnown_ThenKeyRescuedFromKeyring()
    {
        var (desktop, _) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = await _network.PairedAsync(desktop, "PORTABLE");
        var tower = await _network.PairedAsync(desktop, "TOUR");
        await laptop.Engine.RefreshRegistryAsync(_network.Token);
        var rotation = await desktop.Engine.RemoveDeviceAsync(tower.Id, _ => null, _network.Token);
        var joining = _network.Pc("NOUVEAU");
        var review = await joining.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, rotation.RecoveryKey!), _network.Token);
        await joining.Engine.CompleteJoinAsync(review, "NOUVEAU", _network.Token);

        var update = await laptop.Engine.RefreshRegistryAsync(_network.Token);

        Assert.Equal(new[] { "PC-BUREAU", "PORTABLE", "NOUVEAU" }, update.Devices.Select(device => device.Name));
    }

    [Fact]
    public async Task CompleteJoinAsync_WhenRegistryChangedAfterReview_ThenRefusedUntilReviewedAgain()
    {
        var (desktop, recoveryKey) = await _network.ActivatedAsync("PC-BUREAU");
        var laptop = _network.Pc("PORTABLE");
        var review = await laptop.Engine.PrepareJoinAsync(new SyncJoinSecretModel(SyncJoinMethod.Recovery, recoveryKey), _network.Token);
        await _network.PairedAsync(desktop, "TOUR");

        var exception = await Assert.ThrowsAsync<SyncException>(() => laptop.Engine.CompleteJoinAsync(review, "PORTABLE", _network.Token));

        Assert.Equal(SyncEngineMessages.JoinReviewOutdated, exception.Message);
        Assert.Equal(2, (await _network.RegistryAsync()).Entries.Count);
    }

    public void Dispose() => _network.Dispose();
}
