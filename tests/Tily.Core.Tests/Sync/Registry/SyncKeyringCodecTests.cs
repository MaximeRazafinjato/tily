using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncKeyringCodecTests
{
    private readonly SyncTestDevice _desktop = new("PC-BUREAU");
    private readonly SyncTestDevice _laptop = new("PORTABLE");
    private readonly SyncRegistryFixture _fixture;

    public SyncKeyringCodecTests()
    {
        _fixture = SyncRegistryFixture.Genesis(_desktop);
        _fixture.Pair(_desktop, _laptop);
    }

    [Fact]
    public void Verify_WhenSignedByHeadDevice_ThenEnvelopeOpensForRecipient()
    {
        var file = SyncKeyringCodec.Sign(Keyring(), _desktop.Id, _desktop.Signing.PrivateKey);

        var keyring = SyncKeyringCodec.Verify(file, _fixture.Head, _fixture.HeadHash);

        var envelope = SyncKeyringCodec.EnvelopeFor(keyring, SyncKeyringCodec.DeviceRecipient(_laptop.Id))!;
        Assert.Equal(_fixture.DataKey, SyncKeyWrap.Unwrap(_laptop.Exchange.PrivateKey, envelope, _fixture.DataKeyId));
    }

    [Fact]
    public void Verify_WhenSignedByNonMember_ThenUnknownDevice()
    {
        var outsider = new SyncTestDevice("INTRUS");
        var file = SyncKeyringCodec.Sign(Keyring(), outsider.Id, outsider.Signing.PrivateKey);

        var exception = Assert.Throws<SyncException>(() => SyncKeyringCodec.Verify(file, _fixture.Head, _fixture.HeadHash));

        Assert.Equal(SyncMessages.UnknownDevice, exception.Message);
    }

    [Fact]
    public void Verify_WhenSignerFieldNamesAnotherMember_ThenInconsistent()
    {
        var file = SyncKeyringCodec.Sign(Keyring(), _laptop.Id, _desktop.Signing.PrivateKey);

        var exception = Assert.Throws<SyncException>(() => SyncKeyringCodec.Verify(file, _fixture.Head, _fixture.HeadHash));

        Assert.Equal(SyncMessages.RegistryInconsistent, exception.Message);
    }

    [Fact]
    public void Verify_WhenBoundToAnotherHead_ThenInconsistent()
    {
        var file = SyncKeyringCodec.Sign(Keyring() with { RegistryHead = SyncHex.Hash([9]) }, _desktop.Id, _desktop.Signing.PrivateKey);

        var exception = Assert.Throws<SyncException>(() => SyncKeyringCodec.Verify(file, _fixture.Head, _fixture.HeadHash));

        Assert.Equal(SyncMessages.RegistryInconsistent, exception.Message);
    }

    [Fact]
    public void Verify_WhenDeviceEnvelopeMissing_ThenInconsistent()
    {
        var keyring = Keyring();
        var partial = keyring with { Envelopes = keyring.Envelopes.Where(envelope => envelope.Recipient != SyncKeyringCodec.DeviceRecipient(_laptop.Id)).ToList() };
        var file = SyncKeyringCodec.Sign(partial, _desktop.Id, _desktop.Signing.PrivateKey);

        Assert.Throws<SyncException>(() => SyncKeyringCodec.Verify(file, _fixture.Head, _fixture.HeadHash));
    }

    [Fact]
    public void Verify_WhenPayloadAltered_ThenUnknownDevice()
    {
        var file = SyncKeyringCodec.Sign(Keyring(), _desktop.Id, _desktop.Signing.PrivateKey);
        var payload = Convert.FromBase64String(file.Payload);
        payload[10] ^= 1;

        var exception = Assert.Throws<SyncException>(() => SyncKeyringCodec.Verify(file with { Payload = Convert.ToBase64String(payload) }, _fixture.Head, _fixture.HeadHash));

        Assert.Equal(SyncMessages.UnknownDevice, exception.Message);
    }

    [Fact]
    public void OpenPrevious_WhenSealed_ThenReturnsOlderKeys()
    {
        var older = new SyncDataKeyModel(_fixture.DataKeyId, _fixture.DataKey);
        _fixture.NewDataKey();
        var keyring = Keyring() with { DataKeyId = _fixture.DataKeyId, Previous = SyncKeyringCodec.SealPrevious(_fixture.DataKey, _fixture.DataKeyId, [older]) };

        var previous = SyncKeyringCodec.OpenPrevious(keyring, _fixture.DataKey);

        Assert.Equal(older.Key, Assert.Single(previous).Key);
    }

    [Fact]
    public void OpenPrevious_WhenOtherCurrentKey_ThenUndecryptable()
    {
        var keyring = Keyring();

        var exception = Assert.Throws<SyncException>(() => SyncKeyringCodec.OpenPrevious(keyring, SyncKeys.NewDataKey()));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    private SyncKeyringModel Keyring() => new()
    {
        Format = 1,
        Signer = string.Empty,
        RegistrySequence = _fixture.Head.Sequence,
        RegistryHead = _fixture.HeadHash,
        DataKeyId = _fixture.DataKeyId,
        Envelopes =
        [
            SyncKeyWrap.Wrap(_desktop.Exchange.PublicKey, SyncKeyringCodec.DeviceRecipient(_desktop.Id), _fixture.DataKey, _fixture.DataKeyId),
            SyncKeyWrap.Wrap(_laptop.Exchange.PublicKey, SyncKeyringCodec.DeviceRecipient(_laptop.Id), _fixture.DataKey, _fixture.DataKeyId),
            SyncKeyWrap.Wrap(_fixture.RecoveryExchange.PublicKey, SyncKeyringCodec.RecoveryRecipient, _fixture.DataKey, _fixture.DataKeyId)
        ],
        Previous = SyncKeyringCodec.SealPrevious(_fixture.DataKey, _fixture.DataKeyId, [])
    };
}
