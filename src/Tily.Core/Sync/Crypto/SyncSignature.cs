using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncSignature
{
    public const int Length = 64;

    public static byte[] Sign(byte[] privateKey, SyncSigned context, ReadOnlySpan<byte> data)
    {
        try
        {
            using var key = ECDsa.Create();
            key.ImportPkcs8PrivateKey(privateKey, out _);
            return key.SignData(Signed(context, data), HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (CryptographicException)
        {
            throw new SyncException(SyncMessages.Invalid);
        }
    }

    public static bool Verify(byte[] publicKey, SyncSigned context, ReadOnlySpan<byte> data, ReadOnlySpan<byte> signature)
    {
        if (signature.Length != Length)
        {
            return false;
        }

        try
        {
            using var key = ECDsa.Create();
            key.ImportSubjectPublicKeyInfo(publicKey, out _);
            return key.VerifyData(Signed(context, data), signature, HashAlgorithmName.SHA256, DSASignatureFormat.IeeeP1363FixedFieldConcatenation);
        }
        catch (CryptographicException)
        {
            return false;
        }
    }

    private static byte[] Signed(SyncSigned context, ReadOnlySpan<byte> data) =>
        [.. Encoding.UTF8.GetBytes($"tily-sync/{ContextName(context)}/v1\0"), .. data];

    private static string ContextName(SyncSigned context) => context switch
    {
        SyncSigned.Bloc => "bloc",
        SyncSigned.Registre => "registre",
        SyncSigned.Aval => "aval",
        SyncSigned.Trousseau => "trousseau",
        SyncSigned.Depot => "depot",
        _ => throw new ArgumentOutOfRangeException(nameof(context), "Contexte de signature inconnu.")
    };
}
