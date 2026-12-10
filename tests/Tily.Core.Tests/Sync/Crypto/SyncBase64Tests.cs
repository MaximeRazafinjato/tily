using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncBase64Tests
{
    [Fact]
    public void Decode_WhenCanonical_ThenReturnsBytes()
    {
        var decoded = SyncBase64.Decode("AQIDBA==", 16);

        Assert.Equal([1, 2, 3, 4], decoded);
    }

    [Theory]
    [InlineData("AQIDBF==")]
    [InlineData("AQIDBA")]
    [InlineData(" AQIDBA==")]
    [InlineData("AQID\nBA==")]
    [InlineData("AQ-DBA==")]
    public void Decode_WhenNotCanonical_ThenRefused(string value)
    {
        var exception = Assert.Throws<SyncException>(() => SyncBase64.Decode(value, 16));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Fact]
    public void Decode_WhenLongerThanMax_ThenRefused()
    {
        var value = Convert.ToBase64String(new byte[17]);

        Assert.Throws<SyncException>(() => SyncBase64.Decode(value, 16));
    }

    [Fact]
    public void DecodeExact_WhenLengthDiffers_ThenRefused()
    {
        Assert.Throws<SyncException>(() => SyncBase64.DecodeExact("AQIDBA==", 5));
    }
}
