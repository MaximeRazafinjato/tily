using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncKeyWrap
{
    public const int NonceBytes = 12;
    public const int TagBytes = 16;
    public const int MaxRecipientLength = 64;

    public static SyncEnvelopeModel Wrap(byte[] recipientExchangePublic, string recipient, byte[] dataKey, string dataKeyId)
    {
        RequireRecipient(recipient);
        try
        {
            return Sealed(recipientExchangePublic, recipient, dataKey, dataKeyId);
        }
        catch (CryptographicException)
        {
            throw new SyncException(SyncMessages.Invalid);
        }
    }

    private static SyncEnvelopeModel Sealed(byte[] recipientExchangePublic, string recipient, byte[] dataKey, string dataKeyId)
    {
        using var ephemeral = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        var ephemeralPublic = ephemeral.ExportSubjectPublicKeyInfo();
        var wrappingKey = WrappingKey(ephemeral, recipientExchangePublic, ephemeralPublic, recipientExchangePublic, recipient, dataKeyId);
        var nonce = RandomNumberGenerator.GetBytes(NonceBytes);
        var ciphertext = new byte[dataKey.Length];
        var tag = new byte[TagBytes];
        using (var aes = new AesGcm(wrappingKey, TagBytes))
        {
            aes.Encrypt(nonce, dataKey, ciphertext, tag, AssociatedData(recipient, dataKeyId));
        }

        return new SyncEnvelopeModel
        {
            Recipient = recipient,
            EphemeralKey = SyncBase64.Encode(ephemeralPublic),
            Nonce = SyncBase64.Encode(nonce),
            Ciphertext = SyncBase64.Encode(ciphertext),
            Tag = SyncBase64.Encode(tag)
        };
    }

    public static byte[] Unwrap(byte[] recipientExchangePrivate, SyncEnvelopeModel envelope, string dataKeyId)
    {
        try
        {
            RequireRecipient(envelope.Recipient);
            var ephemeralPublic = SyncPublicKeys.Import(envelope.EphemeralKey, SyncKeyUse.Exchange);
            var nonce = SyncBase64.DecodeExact(envelope.Nonce, NonceBytes);
            var ciphertext = SyncBase64.DecodeExact(envelope.Ciphertext, SyncKeys.DataKeyBytes);
            var tag = SyncBase64.DecodeExact(envelope.Tag, TagBytes);
            using var recipientKey = ECDiffieHellman.Create();
            recipientKey.ImportPkcs8PrivateKey(recipientExchangePrivate, out _);
            var wrappingKey = WrappingKey(recipientKey, ephemeralPublic, ephemeralPublic, recipientKey.ExportSubjectPublicKeyInfo(), envelope.Recipient, dataKeyId);
            var dataKey = new byte[SyncKeys.DataKeyBytes];
            using (var aes = new AesGcm(wrappingKey, TagBytes))
            {
                aes.Decrypt(nonce, ciphertext, tag, dataKey, AssociatedData(envelope.Recipient, dataKeyId));
            }

            return string.Equals(SyncKeys.DataKeyIdOf(dataKey), dataKeyId, StringComparison.Ordinal)
                ? dataKey
                : throw new SyncException(SyncMessages.Undecryptable);
        }
        catch (Exception exception) when (exception is SyncException or CryptographicException)
        {
            throw new SyncException(SyncMessages.Undecryptable);
        }
    }

    private static byte[] WrappingKey(ECDiffieHellman own, byte[] peerPublic, byte[] ephemeralPublic, byte[] recipientPublic, string recipient, string dataKeyId)
    {
        using var peer = ECDiffieHellman.Create();
        peer.ImportSubjectPublicKeyInfo(peerPublic, out _);
        var secret = own.DeriveRawSecretAgreement(peer.PublicKey);
        var info = Encoding.UTF8.GetBytes($"tily-sync/enveloppe/v1|{dataKeyId}|{recipient}");
        return HKDF.DeriveKey(HashAlgorithmName.SHA256, secret, SyncKeys.DataKeyBytes, [.. ephemeralPublic, .. recipientPublic], info);
    }

    private static byte[] AssociatedData(string recipient, string dataKeyId) => Encoding.UTF8.GetBytes($"{recipient}|{dataKeyId}");

    private static void RequireRecipient(string? recipient)
    {
        if (recipient is not { Length: > 0 and <= MaxRecipientLength })
        {
            throw new SyncException(SyncMessages.Undecryptable);
        }
    }
}
