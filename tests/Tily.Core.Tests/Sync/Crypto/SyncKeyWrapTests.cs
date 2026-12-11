using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncKeyWrapTests
{
    private const string Recipient = "device:0123456789abcdef0123456789abcdef";

    private readonly SyncKeyPairModel _recipient = SyncKeys.NewExchange();
    private readonly byte[] _dataKey = SyncKeys.NewDataKey();

    [Fact]
    public void Unwrap_WhenWrappedForRecipient_ThenReturnsDataKey()
    {
        var envelope = SyncKeyWrap.Wrap(_recipient.PublicKey, Recipient, _dataKey, DataKeyId);

        var unwrapped = SyncKeyWrap.Unwrap(_recipient.PrivateKey, envelope, DataKeyId);

        Assert.Equal(_dataKey, unwrapped);
    }

    [Fact]
    public void Unwrap_WhenOtherRecipientKey_ThenGenericRefusal()
    {
        var envelope = SyncKeyWrap.Wrap(_recipient.PublicKey, Recipient, _dataKey, DataKeyId);

        var exception = Assert.Throws<SyncException>(() => SyncKeyWrap.Unwrap(SyncKeys.NewExchange().PrivateKey, envelope, DataKeyId));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    [Fact]
    public void Unwrap_WhenRecipientLabelChanged_ThenGenericRefusal()
    {
        var envelope = SyncKeyWrap.Wrap(_recipient.PublicKey, Recipient, _dataKey, DataKeyId) with { Recipient = "recovery" };

        var exception = Assert.Throws<SyncException>(() => SyncKeyWrap.Unwrap(_recipient.PrivateKey, envelope, DataKeyId));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    [Theory]
    [InlineData(nameof(SyncEnvelopeModel.Nonce))]
    [InlineData(nameof(SyncEnvelopeModel.Tag))]
    [InlineData(nameof(SyncEnvelopeModel.Ciphertext))]
    [InlineData(nameof(SyncEnvelopeModel.EphemeralKey))]
    public void Unwrap_WhenFieldAltered_ThenGenericRefusal(string field)
    {
        var envelope = SyncKeyWrap.Wrap(_recipient.PublicKey, Recipient, _dataKey, DataKeyId);
        var altered = field switch
        {
            nameof(SyncEnvelopeModel.Nonce) => envelope with { Nonce = Flip(envelope.Nonce) },
            nameof(SyncEnvelopeModel.Tag) => envelope with { Tag = Flip(envelope.Tag) },
            nameof(SyncEnvelopeModel.Ciphertext) => envelope with { Ciphertext = Flip(envelope.Ciphertext) },
            _ => envelope with { EphemeralKey = Convert.ToBase64String(SyncKeys.NewExchange().PublicKey) }
        };

        var exception = Assert.Throws<SyncException>(() => SyncKeyWrap.Unwrap(_recipient.PrivateKey, altered, DataKeyId));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    [Fact]
    public void Unwrap_WhenOtherDataKeyId_ThenGenericRefusal()
    {
        var envelope = SyncKeyWrap.Wrap(_recipient.PublicKey, Recipient, _dataKey, DataKeyId);

        var exception = Assert.Throws<SyncException>(() => SyncKeyWrap.Unwrap(_recipient.PrivateKey, envelope, SyncKeys.NewId()));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    [Fact]
    public void Unwrap_WhenDataKeyIdNotDerivedFromKey_ThenGenericRefusal()
    {
        var unrelatedId = SyncKeys.NewId();
        var envelope = SyncKeyWrap.Wrap(_recipient.PublicKey, Recipient, _dataKey, unrelatedId);

        var exception = Assert.Throws<SyncException>(() => SyncKeyWrap.Unwrap(_recipient.PrivateKey, envelope, unrelatedId));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    private string DataKeyId => SyncKeys.DataKeyIdOf(_dataKey);

    private static string Flip(string base64)
    {
        var bytes = Convert.FromBase64String(base64);
        bytes[0] ^= 1;
        return Convert.ToBase64String(bytes);
    }
}
