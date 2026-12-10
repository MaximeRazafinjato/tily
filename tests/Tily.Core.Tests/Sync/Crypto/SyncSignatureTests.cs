using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncSignatureTests
{
    private static readonly byte[] Data = "contenu signé"u8.ToArray();

    [Fact]
    public void Verify_WhenSameContext_ThenTrue()
    {
        var pair = SyncKeys.NewSigning();

        var signature = SyncSignature.Sign(pair.PrivateKey, SyncSigned.Bloc, Data);

        Assert.True(SyncSignature.Verify(pair.PublicKey, SyncSigned.Bloc, Data, signature));
    }

    [Fact]
    public void Verify_WhenOtherContext_ThenFalse()
    {
        var pair = SyncKeys.NewSigning();
        var signature = SyncSignature.Sign(pair.PrivateKey, SyncSigned.Bloc, Data);

        var verified = SyncSignature.Verify(pair.PublicKey, SyncSigned.Registre, Data, signature);

        Assert.False(verified);
    }

    [Fact]
    public void Sign_WhenSigned_ThenSixtyFourBytes()
    {
        var signature = SyncSignature.Sign(SyncKeys.NewSigning().PrivateKey, SyncSigned.Depot, Data);

        Assert.Equal(SyncSignature.Length, signature.Length);
    }

    [Fact]
    public void Verify_WhenSignatureLengthWrong_ThenFalseWithoutThrowing()
    {
        var pair = SyncKeys.NewSigning();
        var signature = SyncSignature.Sign(pair.PrivateKey, SyncSigned.Bloc, Data);

        var verified = SyncSignature.Verify(pair.PublicKey, SyncSigned.Bloc, Data, [.. signature, 0]);

        Assert.False(verified);
    }

    [Fact]
    public void Verify_WhenPublicKeyGarbage_ThenFalseWithoutThrowing()
    {
        var verified = SyncSignature.Verify([1, 2, 3], SyncSigned.Bloc, Data, new byte[SyncSignature.Length]);

        Assert.False(verified);
    }

    [Fact]
    public void Verify_WhenOtherKey_ThenFalse()
    {
        var signature = SyncSignature.Sign(SyncKeys.NewSigning().PrivateKey, SyncSigned.Bloc, Data);

        var verified = SyncSignature.Verify(SyncKeys.NewSigning().PublicKey, SyncSigned.Bloc, Data, signature);

        Assert.False(verified);
    }
}
