using System.Security.Cryptography;

namespace Tily.Core.Sync.Crypto;

public static class SyncSealed
{
    public const int NonceBytes = 12;
    public const int TagBytes = 16;

    public static string Seal(byte[] key, ReadOnlySpan<byte> plain, ReadOnlySpan<byte> aad)
    {
        var sealedBytes = new byte[NonceBytes + plain.Length + TagBytes];
        var nonce = sealedBytes.AsSpan(0, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        using (var aes = new AesGcm(key, TagBytes))
        {
            aes.Encrypt(nonce, plain, sealedBytes.AsSpan(NonceBytes, plain.Length), sealedBytes.AsSpan(NonceBytes + plain.Length), aad);
        }

        return SyncBase64.Encode(sealedBytes);
    }

    public static byte[] Open(byte[] key, string sealedText, ReadOnlySpan<byte> aad, int max)
    {
        try
        {
            var sealedBytes = SyncBase64.Decode(sealedText, NonceBytes + max + TagBytes);
            if (sealedBytes.Length < NonceBytes + TagBytes)
            {
                throw new SyncException(SyncMessages.Undecryptable);
            }

            var plain = new byte[sealedBytes.Length - NonceBytes - TagBytes];
            using var aes = new AesGcm(key, TagBytes);
            aes.Decrypt(sealedBytes.AsSpan(0, NonceBytes), sealedBytes.AsSpan(NonceBytes, plain.Length), sealedBytes.AsSpan(NonceBytes + plain.Length), plain, aad);
            return plain;
        }
        catch (Exception exception) when (exception is SyncException or CryptographicException or ArgumentException)
        {
            throw new SyncException(SyncMessages.Undecryptable);
        }
    }
}
