using System.Security.Cryptography;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncKeysTests
{
    private static readonly byte[] Seed = Convert.FromHexString("000102030405060708090a0b0c0d0e0f101112131415161718191a1b1c1d1e1f");

    [Fact]
    public void FromSeed_WhenSameSeedAndPurpose_ThenSamePublicKey()
    {
        var first = SyncKeys.FromSeed(Seed, "secours", SyncKeyUse.Signing);

        var second = SyncKeys.FromSeed(Seed, "secours", SyncKeyUse.Signing);

        Assert.Equal(first.PublicKey, second.PublicKey);
    }

    [Theory]
    [InlineData("secours", SyncKeyUse.Signing, "phrase", SyncKeyUse.Signing)]
    [InlineData("secours", SyncKeyUse.Signing, "secours", SyncKeyUse.Exchange)]
    public void FromSeed_WhenPurposeOrUseDiffers_ThenDifferentKeys(string firstPurpose, SyncKeyUse firstUse, string secondPurpose, SyncKeyUse secondUse)
    {
        var first = SyncKeys.FromSeed(Seed, firstPurpose, firstUse);

        var second = SyncKeys.FromSeed(Seed, secondPurpose, secondUse);

        Assert.NotEqual(PrivateScalar(first, firstUse), PrivateScalar(second, secondUse));
    }

    [Fact]
    public void FromSeed_WhenExported_ThenScalarHasThirtyTwoBytes()
    {
        var pairs = Enumerable.Range(0, 64).Select(index => SyncKeys.FromSeed([(byte)index], "secours", SyncKeyUse.Exchange));

        var lengths = pairs.Select(pair => PrivateScalar(pair, SyncKeyUse.Exchange).Length).Distinct();

        Assert.Equal([SyncKeys.PrivateScalarBytes], lengths);
    }

    [Fact]
    public void FromSeed_WhenPrivateKeyImported_ThenPublicKeyMatches()
    {
        var pair = SyncKeys.FromSeed(Seed, "phrase", SyncKeyUse.Signing);

        var publicKey = SyncKeys.PublicKeyOf(pair.PrivateKey, SyncKeyUse.Signing);

        Assert.Equal(pair.PublicKey, publicKey);
    }

    [Fact]
    public void FromSeed_WhenUsedForSigning_ThenSignatureVerifies()
    {
        var pair = SyncKeys.FromSeed(Seed, "secours", SyncKeyUse.Signing);

        var signature = SyncSignature.Sign(pair.PrivateKey, SyncSigned.Aval, [1, 2, 3]);

        Assert.True(SyncSignature.Verify(pair.PublicKey, SyncSigned.Aval, [1, 2, 3], signature));
    }

    [Fact]
    public void DataKeyIdOf_WhenSameKey_ThenStableLowercaseHex()
    {
        var key = SyncKeys.NewDataKey();

        var id = SyncKeys.DataKeyIdOf(key);

        Assert.Equal(id, SyncKeys.DataKeyIdOf(key.ToArray()));
        Assert.True(SyncHex.IsId(id));
    }

    [Fact]
    public void DataKeyIdOf_WhenDifferentKeys_ThenDifferentIds()
    {
        var first = SyncKeys.DataKeyIdOf(SyncKeys.NewDataKey());

        var second = SyncKeys.DataKeyIdOf(SyncKeys.NewDataKey());

        Assert.NotEqual(first, second);
    }

    [Fact]
    public void NewId_WhenGenerated_ThenThirtyTwoLowercaseHex()
    {
        var id = SyncKeys.NewId();

        Assert.True(SyncHex.IsId(id));
    }

    private static byte[] PrivateScalar(SyncKeyPairModel pair, SyncKeyUse use)
    {
        if (use == SyncKeyUse.Signing)
        {
            using var signing = ECDsa.Create();
            signing.ImportPkcs8PrivateKey(pair.PrivateKey, out _);
            return signing.ExportParameters(true).D!;
        }

        using var exchange = ECDiffieHellman.Create();
        exchange.ImportPkcs8PrivateKey(pair.PrivateKey, out _);
        return exchange.ExportParameters(true).D!;
    }
}
