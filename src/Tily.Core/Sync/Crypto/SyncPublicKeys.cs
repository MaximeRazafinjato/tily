using System.Security.Cryptography;

namespace Tily.Core.Sync.Crypto;

public static class SyncPublicKeys
{
    public const int MaxBytes = 256;

    private const string NistP256Oid = "1.2.840.10045.3.1.7";

    public static byte[] Import(string? base64, SyncKeyUse use)
    {
        var bytes = SyncBase64.Decode(base64, MaxBytes);
        try
        {
            var curve = use == SyncKeyUse.Signing ? SigningCurveOf(bytes) : ExchangeCurveOf(bytes);
            return string.Equals(curve.Oid.Value, NistP256Oid, StringComparison.Ordinal)
                ? bytes
                : throw new SyncException(SyncMessages.Invalid);
        }
        catch (CryptographicException)
        {
            throw new SyncException(SyncMessages.Invalid);
        }
    }

    private static ECCurve SigningCurveOf(byte[] bytes)
    {
        using var key = ECDsa.Create();
        key.ImportSubjectPublicKeyInfo(bytes, out var read);
        return read == bytes.Length ? key.ExportParameters(false).Curve : throw new SyncException(SyncMessages.Invalid);
    }

    private static ECCurve ExchangeCurveOf(byte[] bytes)
    {
        using var key = ECDiffieHellman.Create();
        key.ImportSubjectPublicKeyInfo(bytes, out var read);
        return read == bytes.Length ? key.ExportParameters(false).Curve : throw new SyncException(SyncMessages.Invalid);
    }
}
