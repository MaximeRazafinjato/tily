using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncRegistryRulesTests
{
    private readonly SyncTestDevice _desktop = new("PC-BUREAU");
    private readonly SyncTestDevice _laptop = new("PORTABLE");

    public enum GenesisForgery
    {
        TwoDevices,
        PreviousSet,
        SignerAbsent
    }

    [Theory]
    [InlineData(GenesisForgery.TwoDevices)]
    [InlineData(GenesisForgery.PreviousSet)]
    [InlineData(GenesisForgery.SignerAbsent)]
    public void VerifyFromAnchor_WhenGenesisMalformed_ThenInconsistent(GenesisForgery forgery)
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var genesis = fixture.Head;
        var forged = forgery switch
        {
            GenesisForgery.TwoDevices => genesis with { Devices = [_desktop.Public, _laptop.Public] },
            GenesisForgery.PreviousSet => genesis with { Previous = SyncHex.Hash([1]) },
            _ => genesis with { Devices = [_laptop.Public] }
        };
        fixture.File = fixture.File with { Entries = [], Endorsements = [] };
        fixture.CommitUnchecked(SyncJson.Write(forged), _desktop.Signing.PrivateKey);

        var result = VerifyFromGenesis(fixture);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromAnchor_WhenRecoveryEntryKeepsSameKeys_ThenInconsistent()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.NewDataKey();
        fixture.Commit(fixture.Entry(SyncRegistryKind.Recovery, _desktop), _desktop.Signing.PrivateKey);

        var result = VerifyFromGenesis(fixture);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Theory]
    [InlineData(SyncSecrets.MinPassphraseIterations, SyncSecrets.SaltBytes, null)]
    [InlineData(SyncSecrets.MinPassphraseIterations - 1, SyncSecrets.SaltBytes, SyncMessages.RegistryInconsistent)]
    [InlineData(SyncSecrets.MaxPassphraseIterations + 1, SyncSecrets.SaltBytes, SyncMessages.RegistryInconsistent)]
    [InlineData(SyncSecrets.MinPassphraseIterations, SyncSecrets.SaltBytes - 1, SyncMessages.Invalid)]
    public void VerifyFromAnchor_WhenPassphraseParametersOutOfBounds_ThenRefused(int iterations, int saltBytes, string? expected)
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.NewDataKey();
        var entry = fixture.Entry(SyncRegistryKind.Passphrase, _desktop) with { Passphrase = PassphraseKeys(iterations, saltBytes) };
        fixture.CommitUnchecked(SyncJson.Write(entry), _desktop.Signing.PrivateKey);

        var result = VerifyFromGenesis(fixture);

        Assert.Equal(expected, result.Error);
    }

    [Fact]
    public void VerifyFromAnchor_WhenPairChangesExistingDeviceKey_ThenInconsistent()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var replacedKey = _desktop.Public with { ExchangeKey = Convert.ToBase64String(SyncKeys.NewExchange().PublicKey) };
        var forged = fixture.Head with { Devices = [replacedKey, _laptop.Public] };
        fixture.File = fixture.File with { Entries = [fixture.File.Entries[0]] };
        fixture.CommitUnchecked(SyncJson.Write(forged), _desktop.Signing.PrivateKey);

        var result = VerifyFromGenesis(fixture);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromAnchor_WhenJoinDeclaresCodeMethod_ThenInconsistent()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Join(_laptop, SyncJoinMethod.Code);

        var result = VerifyFromGenesis(fixture);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    private static SyncRegistryVerificationModel VerifyFromGenesis(SyncRegistryFixture fixture) =>
        SyncRegistryChain.VerifyFromAnchor(fixture.File, 0, SyncRegistryChain.HashOf(fixture.File.Entries[0]), fixture.Keys);

    private static SyncPassphraseKeysModel PassphraseKeys(int iterations, int saltBytes) => new()
    {
        Salt = Convert.ToBase64String(new byte[saltBytes]),
        Iterations = iterations,
        SigningKey = Convert.ToBase64String(SyncKeys.NewSigning().PublicKey),
        ExchangeKey = Convert.ToBase64String(SyncKeys.NewExchange().PublicKey)
    };
}
