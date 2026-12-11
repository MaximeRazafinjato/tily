using System.Text;
using System.Text.Json;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncPaddingTests
{
    [Theory]
    [InlineData(0, 4096)]
    [InlineData(4096, 4096)]
    [InlineData(4097, 8192)]
    [InlineData(1_000_000, 1_048_576)]
    public void BucketOf_WhenLength_ThenPowerOfTwoTimesFourKibibytes(int length, int bucket)
    {
        Assert.Equal(bucket, SyncPadding.BucketOf(length));
    }

    [Fact]
    public void Unpad_WhenPadded_ThenRoundTrips()
    {
        var content = Encoding.UTF8.GetBytes("bonjour");

        var unpadded = SyncPadding.Unpad(SyncPadding.Pad(content), 100);

        Assert.Equal(content, unpadded);
    }

    [Fact]
    public void Unpad_WhenDeclaredLengthAboveMax_ThenTooLarge()
    {
        var padded = SyncPadding.Pad(new byte[200]);

        var exception = Assert.Throws<SyncException>(() => SyncPadding.Unpad(padded, 100));

        Assert.Equal(SyncMessages.TooLarge, exception.Message);
    }

    [Fact]
    public void Unpad_WhenTrailingBytesNotZero_ThenInvalid()
    {
        var padded = SyncPadding.Pad(new byte[10]);
        padded[^1] = 1;

        Assert.Throws<SyncException>(() => SyncPadding.Unpad(padded, 100));
    }

    [Fact]
    public void Unpad_WhenDeclaredLengthBeyondBuffer_ThenInvalid()
    {
        var padded = SyncPadding.Pad(new byte[10]);
        padded[0] = 0x7f;

        Assert.Throws<SyncException>(() => SyncPadding.Unpad(padded, int.MaxValue));
    }

    [Fact]
    public void PadJson_WhenPadded_ThenSameJsonAtBucketSize()
    {
        var json = Encoding.UTF8.GetBytes("""{"format":1}""");

        var padded = SyncPadding.PadJson(json);

        Assert.Equal(SyncPadding.MinBucket, padded.Length);
        Assert.Equal(1, JsonDocument.Parse(padded).RootElement.GetProperty("format").GetInt32());
    }
}
