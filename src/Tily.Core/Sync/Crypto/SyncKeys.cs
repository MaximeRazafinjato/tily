using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncKeys
{
    public const int DataKeyBytes = 32;
    public const int PrivateScalarBytes = 32;

    private const int MaxSeedAttempts = 64;
    private static readonly byte[] SeedSalt = Encoding.UTF8.GetBytes("tily-sync/graine/v1");
    private static readonly byte[] DataKeyIdInfo = Encoding.UTF8.GetBytes("tily-sync/id/v1");
    private static readonly byte[] CurveOrder = Convert.FromHexString("FFFFFFFF00000000FFFFFFFFFFFFFFFFBCE6FAADA7179E84F3B9CAC2FC632551");

    public static SyncKeyPairModel NewSigning()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        return new SyncKeyPairModel(key.ExportPkcs8PrivateKey(), key.ExportSubjectPublicKeyInfo());
    }

    public static SyncKeyPairModel NewExchange()
    {
        using var key = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return new SyncKeyPairModel(key.ExportPkcs8PrivateKey(), key.ExportSubjectPublicKeyInfo());
    }

    public static SyncKeyPairModel FromSeed(ReadOnlySpan<byte> seed, string purpose, SyncKeyUse use)
    {
        for (var attempt = 0; attempt < MaxSeedAttempts; attempt++)
        {
            var info = Encoding.UTF8.GetBytes($"{purpose}/{UseName(use)}/{attempt}");
            var scalar = HKDF.DeriveKey(HashAlgorithmName.SHA256, seed.ToArray(), PrivateScalarBytes, SeedSalt, info);
            if (IsValidScalar(scalar))
            {
                return FromScalar(scalar, use);
            }
        }

        throw new SyncException(SyncMessages.Invalid);
    }

    public static byte[] NewDataKey() => RandomNumberGenerator.GetBytes(DataKeyBytes);

    public static string DataKeyIdOf(byte[] dataKey)
    {
        if (dataKey.Length != DataKeyBytes)
        {
            throw new SyncException(SyncMessages.Undecryptable);
        }

        return SyncHex.IdOf(HKDF.Expand(HashAlgorithmName.SHA256, dataKey, SyncHex.IdBytes, DataKeyIdInfo));
    }

    public static string NewId() => Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(SyncHex.IdBytes));

    public static byte[] PublicKeyOf(byte[] privateKey, SyncKeyUse use)
    {
        try
        {
            if (use == SyncKeyUse.Signing)
            {
                using var signing = ECDsa.Create();
                signing.ImportPkcs8PrivateKey(privateKey, out _);
                return signing.ExportSubjectPublicKeyInfo();
            }

            using var exchange = ECDiffieHellman.Create();
            exchange.ImportPkcs8PrivateKey(privateKey, out _);
            return exchange.ExportSubjectPublicKeyInfo();
        }
        catch (CryptographicException)
        {
            throw new SyncException(SyncMessages.Invalid);
        }
    }

    private static SyncKeyPairModel FromScalar(byte[] scalar, SyncKeyUse use)
    {
        var parameters = new ECParameters { Curve = ECCurve.NamedCurves.nistP256, D = scalar };
        if (use == SyncKeyUse.Signing)
        {
            using var signing = ECDsa.Create(parameters);
            return new SyncKeyPairModel(signing.ExportPkcs8PrivateKey(), signing.ExportSubjectPublicKeyInfo());
        }

        using var exchange = ECDiffieHellman.Create(parameters);
        return new SyncKeyPairModel(exchange.ExportPkcs8PrivateKey(), exchange.ExportSubjectPublicKeyInfo());
    }

    private static bool IsValidScalar(ReadOnlySpan<byte> scalar) =>
        scalar.IndexOfAnyExcept((byte)0) >= 0 && scalar.SequenceCompareTo(CurveOrder) < 0;

    private static string UseName(SyncKeyUse use) => use == SyncKeyUse.Signing ? "signature" : "echange";
}
