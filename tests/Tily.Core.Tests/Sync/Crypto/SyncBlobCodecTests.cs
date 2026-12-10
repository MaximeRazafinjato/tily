using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncBlobCodecTests
{
    private readonly byte[] _dataKey = SyncKeys.NewDataKey();
    private readonly SyncKeyPairModel _signing = SyncKeys.NewSigning();
    private readonly byte[] _payload = Encoding.UTF8.GetBytes("""{"format":1,"leader":null}""");

    [Fact]
    public void Open_WhenSealed_ThenReturnsPayload()
    {
        var blob = Seal(_payload);

        var opened = SyncBlobCodec.Open(blob, _dataKey, SyncCategories.MaxPayloadBytes(SyncCategory.Shortcuts));

        Assert.Equal(_payload, opened);
    }

    [Fact]
    public void ReadHeader_WhenSealed_ThenReturnsHeader()
    {
        var header = Header();

        var read = SyncBlobCodec.ReadHeader(Seal(_payload));

        Assert.Equal(header, read);
    }

    [Fact]
    public void VerifySignature_WhenEmitterKey_ThenTrue()
    {
        var blob = Seal(_payload);

        Assert.True(SyncBlobCodec.VerifySignature(blob, _signing.PublicKey));
    }

    [Fact]
    public void VerifySignature_WhenOtherDevice_ThenFalse()
    {
        var blob = Seal(_payload);

        Assert.False(SyncBlobCodec.VerifySignature(blob, SyncKeys.NewSigning().PublicKey));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    [InlineData(10)]
    [InlineData(20)]
    [InlineData(35)]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(-70)]
    [InlineData(-10)]
    public void VerifySignature_WhenAnyBitFlipped_ThenFalse(int offset)
    {
        var blob = Seal(_payload);
        blob[offset < 0 ? blob.Length + offset : offset] ^= 0x01;

        Assert.False(SyncBlobCodec.VerifySignature(blob, _signing.PublicKey));
    }

    [Theory]
    [InlineData(5)]
    [InlineData(20)]
    [InlineData(35)]
    [InlineData(50)]
    [InlineData(100)]
    [InlineData(-70)]
    public void Open_WhenHeaderNonceCiphertextOrTagFlipped_ThenRefused(int offset)
    {
        var blob = Seal(_payload);
        blob[offset < 0 ? blob.Length + offset : offset] ^= 0x01;

        Assert.Throws<SyncException>(() => SyncBlobCodec.Open(blob, _dataKey, SyncCategories.MaxPayloadBytes(SyncCategory.Shortcuts)));
    }

    [Fact]
    public void Open_WhenOtherDataKey_ThenUndecryptable()
    {
        var blob = Seal(_payload);

        var exception = Assert.Throws<SyncException>(() => SyncBlobCodec.Open(blob, SyncKeys.NewDataKey(), SyncCategories.MaxPayloadBytes(SyncCategory.Shortcuts)));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    [Fact]
    public void Seal_WhenPayloadAboveCategoryMax_ThenTooLarge()
    {
        var payload = new byte[SyncCategories.MaxPayloadBytes(SyncCategory.Shortcuts)];

        var exception = Assert.Throws<SyncException>(() => Seal(payload));

        Assert.Equal(SyncMessages.TooLarge, exception.Message);
    }

    [Fact]
    public void Open_WhenPayloadAboveCallerMax_ThenRefused()
    {
        var blob = Seal(new byte[10_000]);

        Assert.Throws<SyncException>(() => SyncBlobCodec.Open(blob, _dataKey, 5_000));
    }

    [Theory]
    [InlineData(0, 4096)]
    [InlineData(4092, 4096)]
    [InlineData(4093, 8192)]
    [InlineData(20_000, 32_768)]
    public void Seal_WhenPayloadSize_ThenBlobSizeRevealsOnlyBucket(int payloadLength, int bucket)
    {
        var blob = Seal(new byte[payloadLength]);

        Assert.Equal(SyncBlobCodec.Overhead + bucket, blob.Length);
    }

    [Fact]
    public void ReadHeader_WhenNewerFormat_ThenAsksForUpdate()
    {
        var blob = Seal(_payload);
        blob[4] = 2;

        var exception = Assert.Throws<SyncException>(() => SyncBlobCodec.ReadHeader(blob));

        Assert.Equal(SyncMessages.NewerFormat, exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(7)]
    public void ReadHeader_WhenCategoryUnknown_ThenInvalid(byte category)
    {
        var blob = Seal(_payload);
        blob[5] = category;

        var exception = Assert.Throws<SyncException>(() => SyncBlobCodec.ReadHeader(blob));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Fact]
    public void ReadHeader_WhenVersionAboveMax_ThenInvalid()
    {
        var blob = Seal(_payload);
        blob[6] = 0xff;

        Assert.Throws<SyncException>(() => SyncBlobCodec.ReadHeader(blob));
    }

    [Fact]
    public void ReadHeader_WhenTooShort_ThenInvalid()
    {
        Assert.Throws<SyncException>(() => SyncBlobCodec.ReadHeader(new byte[100]));
    }

    private SyncBlobHeaderModel Header() => new(SyncCategory.Shortcuts, 12, "0123456789abcdef0123456789abcdef", SyncKeys.DataKeyIdOf(_dataKey));

    private byte[] Seal(byte[] payload) => SyncBlobCodec.Seal(Header(), payload, _dataKey, _signing.PrivateKey);
}
