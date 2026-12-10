using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncRegistryAnchorTests
{
    private readonly SyncTestDevice _desktop = new("PC-BUREAU");
    private readonly SyncTestDevice _laptop = new("PORTABLE");
    private readonly SyncTestDevice _intruder = new("INTRUS");

    [Fact]
    public void Append_WhenChainHasMaxEntries_ThenChainFull()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var full = fixture.File with { Entries = Enumerable.Repeat(fixture.File.Entries[0], SyncRegistryChain.MaxEntries).ToList() };

        var exception = Assert.Throws<SyncException>(() => SyncRegistryChain.Append(full, fixture.Entry(SyncRegistryKind.Rename, _desktop), _desktop.Signing.PrivateKey, null));

        Assert.Equal(SyncMessages.ChainFull, exception.Message);
    }

    [Fact]
    public void Append_WhenPreviousDoesNotMatchHead_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var entry = fixture.Entry(SyncRegistryKind.Rename, _desktop) with { Previous = SyncHex.Hash([2]) };

        Assert.Throws<SyncException>(() => SyncRegistryChain.Append(fixture.File, entry, _desktop.Signing.PrivateKey, null));
    }

    [Fact]
    public void VerifyFromAnchor_WhenHashMatches_ThenWholeChainReturned()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromAnchor(fixture.File, 1, fixture.HeadHash, fixture.Keys, _laptop.Id);

        Assert.True(result.IsValid, result.Error);
        Assert.Equal(2, result.Chain.Count);
    }

    [Fact]
    public void VerifyFromAnchor_WhenHashDiffers_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromAnchor(fixture.File, 1, SyncHex.Hash([3]));

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromAnchor_WhenPrefixReplaced_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var anchorHash = fixture.HeadHash;
        var forged = SyncRegistryFixture.Genesis(_intruder);
        var tampered = fixture.File with { Entries = [forged.File.Entries[0], fixture.File.Entries[1]] };

        var result = SyncRegistryChain.VerifyFromAnchor(tampered, 1, anchorHash);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromAnchor_WhenAnchorBeyondHead_ThenRollback()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);

        var result = SyncRegistryChain.VerifyFromAnchor(fixture.File, 4, fixture.HeadHash);

        Assert.Equal(SyncMessages.RegistryRollback, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenRecoveryKeysEndorsed_ThenValidFromAnchor()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromEndorsement(fixture.File, SyncEndorsementKind.Recovery, fixture.RecoverySigning.PublicKey, fixture.RecoveryExchange.PublicKey, fixture.Keys);

        Assert.True(result.IsValid, result.Error);
        Assert.Equal([_laptop.Id], result.Added.Select(added => added.Id));
    }

    [Fact]
    public void VerifyFromEndorsement_WhenPassphraseEndorsed_ThenValid()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.SetPassphrase(_desktop);

        var result = SyncRegistryChain.VerifyFromEndorsement(fixture.File, SyncEndorsementKind.Passphrase, fixture.PassphraseSigning!.PublicKey, fixture.PassphraseExchange!.PublicKey, fixture.Keys);

        Assert.True(result.IsValid, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenEndorsementForged_ThenWrongRecoveryKey()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var forgedSigning = SyncKeys.NewSigning();
        var forged = SyncRegistryChain.Endorse(fixture.File, SyncEndorsementKind.Recovery, 0, forgedSigning.PrivateKey);

        var result = SyncRegistryChain.VerifyFromEndorsement(forged, SyncEndorsementKind.Recovery, forgedSigning.PublicKey, SyncKeys.NewExchange().PublicKey);

        Assert.Equal(SyncMessages.WrongRecoveryKey, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenOtherDeviceRemoved_ThenOldRecoveryKeyIsStale()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var oldSigning = fixture.RecoverySigning;
        var oldExchange = fixture.RecoveryExchange;
        fixture.Remove(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromEndorsement(fixture.File, SyncEndorsementKind.Recovery, oldSigning.PublicKey, oldExchange.PublicKey, fixture.Keys);

        Assert.Equal(SyncMessages.StaleRecoveryKey, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenOldEndorsementReinjectedAfterRemoval_ThenStale()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var oldSigning = fixture.RecoverySigning;
        var oldExchange = fixture.RecoveryExchange;
        var oldEndorsements = fixture.File.Endorsements;
        fixture.Remove(_desktop, _laptop);
        var replayed = fixture.File with { Endorsements = oldEndorsements };

        var result = SyncRegistryChain.VerifyFromEndorsement(replayed, SyncEndorsementKind.Recovery, oldSigning.PublicKey, oldExchange.PublicKey, fixture.Keys);

        Assert.Equal(SyncMessages.StaleRecoveryKey, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenPassphraseInvalidatedByRemoval_ThenStalePassphrase()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        fixture.SetPassphrase(_desktop);
        var oldSigning = fixture.PassphraseSigning!;
        var oldExchange = fixture.PassphraseExchange!;
        fixture.Remove(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromEndorsement(fixture.File, SyncEndorsementKind.Passphrase, oldSigning.PublicKey, oldExchange.PublicKey, fixture.Keys);

        Assert.Equal(SyncMessages.StalePassphrase, result.Error);
    }

    [Theory]
    [InlineData("autre", 0)]
    [InlineData("Recovery", 0)]
    [InlineData("passphrase", 2)]
    [InlineData("passphrase", -1)]
    [InlineData("recovery", 1)]
    public void VerifyFromTrusted_WhenEndorsementMalformed_ThenInconsistent(string kind, int sequence)
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var extra = new SyncEndorsementModel { Kind = kind, Sequence = sequence, Signature = fixture.File.Endorsements[0].Signature };
        var tampered = fixture.File with { Endorsements = [.. fixture.File.Endorsements, extra] };

        var result = SyncRegistryChain.VerifyFromTrusted(tampered, fixture.Local(), fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenEndorsementNull_ThenInconsistent()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var tampered = fixture.File with { Endorsements = [.. fixture.File.Endorsements, null!] };

        var result = SyncRegistryChain.VerifyFromTrusted(tampered, fixture.Local(), fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenEndorsementSignatureMalformed_ThenOldRecoveryKeyStillStale()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var oldSigning = fixture.RecoverySigning;
        var oldExchange = fixture.RecoveryExchange;
        fixture.RenewRecovery(_desktop);
        var tampered = fixture.File with { Endorsements = [fixture.File.Endorsements[0] with { Signature = "!!" }] };

        var result = SyncRegistryChain.VerifyFromEndorsement(tampered, SyncEndorsementKind.Recovery, oldSigning.PublicKey, oldExchange.PublicKey, fixture.Keys);

        Assert.Equal(SyncMessages.StaleRecoveryKey, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenEndorsementsRemovedAndHeadCarriesKeys_ThenNotStale()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var stripped = fixture.File with { Endorsements = [] };

        var result = SyncRegistryChain.VerifyFromEndorsement(stripped, SyncEndorsementKind.Recovery, fixture.RecoverySigning.PublicKey, fixture.RecoveryExchange.PublicKey, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromEndorsement_WhenNoEndorsementAndKeysUnknown_ThenWrongPassphrase()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);

        var result = SyncRegistryChain.VerifyFromEndorsement(fixture.File, SyncEndorsementKind.Passphrase, SyncKeys.NewSigning().PublicKey, SyncKeys.NewExchange().PublicKey, fixture.Keys);

        Assert.Equal(SyncMessages.WrongPassphrase, result.Error);
    }

    [Fact]
    public void Winner_WhenSeveralValidHeads_ThenSmallestHeadHash()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var fork = fixture.Fork();
        fixture.Pair(_desktop, _laptop);
        fork.Pair(_desktop, _intruder);
        var candidates = new[] { fixture, fork }
            .Select(candidate => SyncRegistryChain.VerifyFromAnchor(candidate.File, 0, SyncRegistryChain.HashOf(candidate.File.Entries[0]), candidate.Keys))
            .ToList();

        var winner = SyncRegistryChain.Winner(candidates);

        Assert.Equal(candidates.Select(candidate => candidate.HeadHash).Order(StringComparer.Ordinal).First(), winner!.HeadHash);
    }
}
