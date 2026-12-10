using System.Buffers.Binary;
using System.Security.Cryptography;

namespace Tily.Core.Sync.Crypto;

public static class SyncBlobCodec
{
    public const byte Format = 1;
    public const long MaxVersion = (1L << 53) - 1;
    public const int HeaderBytes = 46;
    public const int NonceBytes = 12;
    public const int TagBytes = 16;
    public const int Overhead = HeaderBytes + NonceBytes + TagBytes + SyncSignature.Length;

    private static readonly byte[] Magic = "TSY1"u8.ToArray();
    private const int FormatOffset = 4;
    private const int CategoryOffset = 5;
    private const int VersionOffset = 6;
    private const int EmitterOffset = 14;
    private const int DataKeyIdOffset = 30;

    public static byte[] Seal(SyncBlobHeaderModel header, ReadOnlySpan<byte> payload, byte[] dataKey, byte[] signingPrivate)
    {
        if (payload.Length + SyncPadding.LengthBytes > SyncCategories.MaxPayloadBytes(header.Category))
        {
            throw new SyncException(SyncMessages.TooLarge);
        }

        var padded = SyncPadding.Pad(payload);
        var blob = new byte[Overhead + padded.Length];
        WriteHeader(header, blob);
        var nonce = blob.AsSpan(HeaderBytes, NonceBytes);
        RandomNumberGenerator.Fill(nonce);
        var cipherEnd = HeaderBytes + NonceBytes + padded.Length;
        using (var aes = new AesGcm(SyncContentKeys.For(dataKey, header.Category), TagBytes))
        {
            aes.Encrypt(nonce, padded, blob.AsSpan(HeaderBytes + NonceBytes, padded.Length), blob.AsSpan(cipherEnd, TagBytes), blob.AsSpan(0, HeaderBytes));
        }

        var signedEnd = cipherEnd + TagBytes;
        SyncSignature.Sign(signingPrivate, SyncSigned.Bloc, blob.AsSpan(0, signedEnd)).CopyTo(blob, signedEnd);
        return blob;
    }

    public static SyncBlobHeaderModel ReadHeader(ReadOnlySpan<byte> blob)
    {
        if (blob.Length < Overhead + SyncPadding.MinBucket || !blob[..Magic.Length].SequenceEqual(Magic))
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        var format = blob[FormatOffset];
        if (format != Format)
        {
            throw new SyncException(format > Format ? SyncMessages.NewerFormat : SyncMessages.Invalid);
        }

        var category = (SyncCategory)blob[CategoryOffset];
        var version = BinaryPrimitives.ReadUInt64BigEndian(blob[VersionOffset..]);
        if (!Enum.IsDefined(category) || version is < 1 or > MaxVersion)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        return new SyncBlobHeaderModel(
            category,
            (long)version,
            Convert.ToHexStringLower(blob.Slice(EmitterOffset, SyncHex.IdBytes)),
            Convert.ToHexStringLower(blob.Slice(DataKeyIdOffset, SyncHex.IdBytes)));
    }

    public static bool VerifySignature(ReadOnlySpan<byte> blob, byte[] signingPublic) =>
        blob.Length >= Overhead && SyncSignature.Verify(signingPublic, SyncSigned.Bloc, blob[..^SyncSignature.Length], blob[^SyncSignature.Length..]);

    public static byte[] Open(ReadOnlySpan<byte> blob, byte[] dataKey, int maxPayloadBytes)
    {
        var header = ReadHeader(blob);
        var paddedLength = blob.Length - Overhead;
        if (paddedLength > SyncPadding.BucketOf(maxPayloadBytes))
        {
            throw new SyncException(SyncMessages.TooLarge);
        }

        var padded = new byte[paddedLength];
        try
        {
            using var aes = new AesGcm(SyncContentKeys.For(dataKey, header.Category), TagBytes);
            aes.Decrypt(
                blob.Slice(HeaderBytes, NonceBytes),
                blob.Slice(HeaderBytes + NonceBytes, paddedLength),
                blob.Slice(HeaderBytes + NonceBytes + paddedLength, TagBytes),
                padded,
                blob[..HeaderBytes]);
        }
        catch (Exception exception) when (exception is CryptographicException or SyncException)
        {
            throw new SyncException(SyncMessages.Undecryptable);
        }

        return SyncPadding.Unpad(padded, maxPayloadBytes - SyncPadding.LengthBytes);
    }

    private static void WriteHeader(SyncBlobHeaderModel header, Span<byte> blob)
    {
        if (!Enum.IsDefined(header.Category) || header.Version is < 1 or > MaxVersion)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        Magic.CopyTo(blob);
        blob[FormatOffset] = Format;
        blob[CategoryOffset] = (byte)header.Category;
        BinaryPrimitives.WriteUInt64BigEndian(blob[VersionOffset..], (ulong)header.Version);
        SyncHex.IdBytesOf(header.Emitter).CopyTo(blob[EmitterOffset..]);
        SyncHex.IdBytesOf(header.DataKeyId).CopyTo(blob[DataKeyIdOffset..]);
    }
}
