using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncFingerprintTests
{
    private readonly byte[] _signing = SyncKeys.NewSigning().PublicKey;
    private readonly byte[] _exchange = SyncKeys.NewExchange().PublicKey;

    [Fact]
    public void Of_WhenComputed_ThenEightGroupsOfUppercaseHex()
    {
        var fingerprint = SyncFingerprint.Of(_signing, _exchange);

        Assert.Matches("^[0-9A-F]{4}(-[0-9A-F]{4}){7}$", fingerprint);
    }

    [Fact]
    public void Of_WhenSameKeys_ThenStable()
    {
        Assert.Equal(SyncFingerprint.Of(_signing, _exchange), SyncFingerprint.Of(_signing, _exchange));
    }

    [Fact]
    public void Of_WhenExchangeKeyChanges_ThenDifferent()
    {
        var other = SyncFingerprint.Of(_signing, SyncKeys.NewExchange().PublicKey);

        Assert.NotEqual(SyncFingerprint.Of(_signing, _exchange), other);
    }

    [Fact]
    public void Of_WhenSigningKeyChanges_ThenDifferent()
    {
        var other = SyncFingerprint.Of(SyncKeys.NewSigning().PublicKey, _exchange);

        Assert.NotEqual(SyncFingerprint.Of(_signing, _exchange), other);
    }
}
