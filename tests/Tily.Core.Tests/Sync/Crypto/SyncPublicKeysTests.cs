using System.Security.Cryptography;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncPublicKeysTests
{
    [Theory]
    [InlineData(SyncKeyUse.Signing)]
    [InlineData(SyncKeyUse.Exchange)]
    public void Import_WhenCanonicalP256Key_ThenReturnsBytes(SyncKeyUse use)
    {
        var pair = use == SyncKeyUse.Signing ? SyncKeys.NewSigning() : SyncKeys.NewExchange();

        var imported = SyncPublicKeys.Import(Convert.ToBase64String(pair.PublicKey), use);

        Assert.Equal(pair.PublicKey, imported);
    }

    [Fact]
    public void Import_WhenOtherCurve_ThenRefused()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP384);
        var encoded = Convert.ToBase64String(key.ExportSubjectPublicKeyInfo());

        var exception = Assert.Throws<SyncException>(() => SyncPublicKeys.Import(encoded, SyncKeyUse.Signing));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Fact]
    public void Import_WhenTruncated_ThenRefused()
    {
        var key = SyncKeys.NewSigning().PublicKey;
        var encoded = Convert.ToBase64String(key[..^3]);

        Assert.Throws<SyncException>(() => SyncPublicKeys.Import(encoded, SyncKeyUse.Signing));
    }

    [Fact]
    public void Import_WhenTrailingBytes_ThenRefused()
    {
        var key = SyncKeys.NewSigning().PublicKey;
        var encoded = Convert.ToBase64String([.. key, 0]);

        Assert.Throws<SyncException>(() => SyncPublicKeys.Import(encoded, SyncKeyUse.Signing));
    }

    [Theory]
    [InlineData(" ")]
    [InlineData("\n")]
    [InlineData("=")]
    public void Import_WhenBase64NotCanonical_ThenRefused(string suffix)
    {
        var encoded = Convert.ToBase64String(SyncKeys.NewExchange().PublicKey) + suffix;

        Assert.Throws<SyncException>(() => SyncPublicKeys.Import(encoded, SyncKeyUse.Exchange));
    }

    [Fact]
    public void Import_WhenNull_ThenRefused()
    {
        Assert.Throws<SyncException>(() => SyncPublicKeys.Import(null, SyncKeyUse.Exchange));
    }
}
