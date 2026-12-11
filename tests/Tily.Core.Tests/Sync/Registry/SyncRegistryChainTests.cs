using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncRegistryChainTests
{
    private readonly SyncTestDevice _desktop = new("PC-BUREAU");
    private readonly SyncTestDevice _laptop = new("PORTABLE");
    private readonly SyncTestDevice _intruder = new("INTRUS");
    private readonly SyncTestDevice _tablet = new("TABLETTE");

    [Fact]
    public void VerifyFromTrusted_WhenPairedDeviceAppended_ThenAddedWithCodeMethod()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Pair(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys, _desktop.Id);

        Assert.True(result.IsValid, result.Error);
        Assert.Equal([new SyncDeviceAddedModel(_laptop.Id, SyncJoinMethod.Code, SyncRegistryFixture.Start.AddMinutes(1))], result.Added);
        Assert.Equal(fixture.HeadHash, result.HeadHash);
    }

    [Fact]
    public void VerifyFromTrusted_WhenUnchanged_ThenValidWithoutChanges()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, fixture.Local(), fixture.Keys, _desktop.Id);

        Assert.True(result.IsValid, result.Error);
        Assert.Empty(result.Added);
        Assert.False(result.Rotated);
    }

    [Fact]
    public void VerifyFromTrusted_WhenSignedByUnknownDevice_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Members.Add(_intruder);
        fixture.Commit(fixture.Entry(SyncRegistryKind.Pair, _desktop), _intruder.Signing.PrivateKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.UnknownDevice, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenSignatureInvalidAndPayloadNotJson_ThenSignatureMessage()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.CommitUnchecked(Encoding.UTF8.GetBytes("pas du JSON"), _intruder.Signing.PrivateKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.UnknownDevice, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenPreviousHashWrong_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Members.Add(_laptop);
        var entry = fixture.Entry(SyncRegistryKind.Pair, _desktop) with { Previous = SyncHex.Hash([1]) };
        fixture.CommitUnchecked(SyncJson.Write(entry), _desktop.Signing.PrivateKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenSequenceSkipped_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Members.Add(_laptop);
        var entry = fixture.Entry(SyncRegistryKind.Pair, _desktop) with { Sequence = 2 };
        fixture.CommitUnchecked(SyncJson.Write(entry), _desktop.Signing.PrivateKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenRemoteShorterThanLocal_ThenRollbackAndDivergedAlert()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var older = fixture.File;
        fixture.Pair(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromTrusted(older, fixture.Local(), fixture.Keys);

        Assert.Equal(SyncMessages.RegistryRollback, result.Error);
        Assert.True(result.Diverged);
    }

    [Fact]
    public void VerifyFromTrusted_WhenRemoteForked_ThenDivergedAlert()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var fork = fixture.Fork();
        fixture.Pair(_desktop, _laptop);
        fork.Pair(_desktop, _intruder);

        var result = SyncRegistryChain.VerifyFromTrusted(fork.File, fixture.Local(), fixture.Keys);

        Assert.Equal(SyncMessages.RegistryDiverged, result.Error);
        Assert.True(result.Diverged);
    }

    [Fact]
    public void VerifyFromTrusted_WhenRemoveAddsDevice_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        fixture.Members.Add(_intruder);
        fixture.NewDataKey();
        fixture.Commit(fixture.Entry(SyncRegistryKind.Remove, _desktop), _desktop.Signing.PrivateKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenJoinWithoutProof_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Members.Add(_laptop);
        fixture.Commit(fixture.Entry(SyncRegistryKind.Join, _laptop), _laptop.Signing.PrivateKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.False(result.IsValid);
    }

    [Fact]
    public void VerifyFromTrusted_WhenJoinProofForged_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Members.Add(_laptop);
        fixture.Commit(fixture.Entry(SyncRegistryKind.Join, _laptop), _laptop.Signing.PrivateKey, SyncKeys.NewDataKey());

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenJoinProofUnderOlderKey_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        var olderKey = fixture.DataKey;
        fixture.RenewRecovery(_desktop);
        fixture.Members.Add(_laptop);
        fixture.Commit(fixture.Entry(SyncRegistryKind.Join, _laptop), _laptop.Signing.PrivateKey, olderKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenJoinedWithProof_ThenAddedWithItsMethod()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Join(_laptop, SyncJoinMethod.Recovery);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys, _desktop.Id);

        Assert.True(result.IsValid, result.Error);
        Assert.Equal(SyncJoinMethod.Recovery, Assert.Single(result.Added).Method);
    }

    [Fact]
    public void VerifyFromTrusted_WhenPassphraseEntryKeepsDataKey_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.SetPassphrase(_desktop, false);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenRenameTouchesAnotherDevice_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        var index = fixture.Names.FindIndex(name => name.Id == _laptop.Id);
        fixture.Names[index] = fixture.Names[index] with { Name = "AUTRE" };
        fixture.Commit(fixture.Entry(SyncRegistryKind.Rename, _desktop), _desktop.Signing.PrivateKey);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenSignerRenamesItself_ThenValid()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        fixture.Rename(_laptop, "PORTABLE-PRO");

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.True(result.IsValid, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenNameDuplicatedWithOtherCase_ThenRefused()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var local = fixture.Local();
        fixture.Pair(_desktop, new SyncTestDevice("pc-bureau"));

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys);

        Assert.Equal(SyncMessages.RegistryInconsistent, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenOtherDeviceRemoved_ThenRotatedAndRemovedListed()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        fixture.Remove(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys, _desktop.Id);

        Assert.True(result.IsValid, result.Error);
        Assert.True(result.Rotated);
        Assert.Equal([_laptop.Id], result.Removed);
        Assert.False(result.ThisDeviceRemoved);
    }

    [Fact]
    public void VerifyFromTrusted_WhenThisDeviceRemoved_ThenFlaggedEvenWithoutNewKey()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        var laptopKeys = fixture.Keys;
        fixture.Remove(_desktop, _laptop);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, laptopKeys, _laptop.Id);

        Assert.True(result.IsValid, result.Error);
        Assert.True(result.ThisDeviceRemoved);
    }

    [Fact]
    public void VerifyFromTrusted_WhenJoinFollowsUnknownRotation_ThenMissingDataKeyUntilNewKeyGiven()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        var laptopKeys = fixture.Keys;
        fixture.SetPassphrase(_desktop);
        fixture.Join(_tablet, SyncJoinMethod.Passphrase);

        var missing = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, laptopKeys, _laptop.Id);
        var completed = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, new SyncDataKeysModel([.. laptopKeys.Keys, fixture.DataKeys[^1]]), _laptop.Id);

        Assert.Equal(fixture.DataKeyId, missing.MissingDataKeyId);
        Assert.Equal(SyncMessages.MissingDataKey, missing.Error);
        Assert.True(completed.IsValid, completed.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenJoinFollowsRemovalOfThisDevice_ThenThisDeviceRemoved()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        var laptopKeys = fixture.Keys;
        fixture.Remove(_desktop, _laptop);
        var removalHash = fixture.HeadHash;
        fixture.Join(_tablet, SyncJoinMethod.Recovery);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, laptopKeys, _laptop.Id);

        Assert.True(result.ThisDeviceRemoved, result.Error);
        Assert.Equal(removalHash, result.HeadHash);
        Assert.Equal(3, result.Chain.Count);
    }

    [Fact]
    public void VerifyFromTrusted_WhenDeviceLeavesByItself_ThenValid()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        fixture.Pair(_desktop, _laptop);
        var local = fixture.Local();
        fixture.Remove(_laptop, _laptop, false);

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, local, fixture.Keys, _desktop.Id);

        Assert.True(result.IsValid, result.Error);
    }

    [Fact]
    public void VerifyFromTrusted_WhenMoreThanMaxEntries_ThenChainFull()
    {
        var fixture = SyncRegistryFixture.Genesis(_desktop);
        var oversized = fixture.File with { Entries = Enumerable.Repeat(fixture.File.Entries[0], SyncRegistryChain.MaxEntries + 1).ToList() };

        var result = SyncRegistryChain.VerifyFromTrusted(oversized, fixture.Local(), fixture.Keys);

        Assert.Equal(SyncMessages.ChainFull, result.Error);
    }
}
