using Tily.Core.Appearance;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncEnumsTests
{
    [Fact]
    public void TryParse_WhenExactName_ThenValue()
    {
        var parsed = SyncEnums.TryParse<AmbianceFit>("contain", out var fit);

        Assert.True(parsed);
        Assert.Equal(AmbianceFit.Contain, fit);
    }

    [Fact]
    public void TryParse_WhenDashedName_ThenValue()
    {
        var parsed = SyncEnums.TryParse<AmbianceGradientType>("aurore-sapins", out var type);

        Assert.True(parsed);
        Assert.Equal(AmbianceGradientType.AuroreSapins, type);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("COVER")]
    [InlineData("Cover")]
    [InlineData(" cover")]
    [InlineData("0")]
    [InlineData("1")]
    [InlineData("cover\u0000")]
    public void TryParse_WhenNotExactName_ThenFalse(string? received)
    {
        var parsed = SyncEnums.TryParse<AmbianceFit>(received, out _);

        Assert.False(parsed);
    }

    [Fact]
    public void Name_WhenRegistryKind_ThenJsonName()
    {
        Assert.Equal("passphrase", SyncEnums.Name(SyncRegistryKind.Passphrase));
    }
}
