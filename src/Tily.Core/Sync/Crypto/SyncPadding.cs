using System.Buffers.Binary;

namespace Tily.Core.Sync.Crypto;

public static class SyncPadding
{
    public const int MinBucket = 4096;
    public const int MaxBucket = 1 << 30;
    public const int LengthBytes = 4;

    private const byte JsonSpace = (byte)' ';

    public static int BucketOf(int length)
    {
        if (length < 0 || length > MaxBucket)
        {
            throw new SyncException(SyncMessages.TooLarge);
        }

        var bucket = MinBucket;
        while (bucket < length)
        {
            bucket <<= 1;
        }

        return bucket;
    }

    public static byte[] Pad(ReadOnlySpan<byte> content)
    {
        var padded = new byte[BucketOf(content.Length + LengthBytes)];
        BinaryPrimitives.WriteUInt32BigEndian(padded, (uint)content.Length);
        content.CopyTo(padded.AsSpan(LengthBytes));
        return padded;
    }

    public static byte[] Unpad(ReadOnlySpan<byte> padded, int max)
    {
        if (padded.Length < LengthBytes)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        var length = BinaryPrimitives.ReadUInt32BigEndian(padded);
        if (length > (uint)Math.Max(max, 0))
        {
            throw new SyncException(SyncMessages.TooLarge);
        }

        var end = LengthBytes + (int)length;
        if (end > padded.Length || padded.Length != BucketOf(end) || padded[end..].IndexOfAnyExcept((byte)0) >= 0)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        return padded[LengthBytes..end].ToArray();
    }

    public static byte[] PadJson(byte[] utf8)
    {
        var padded = new byte[BucketOf(utf8.Length)];
        utf8.CopyTo(padded, 0);
        padded.AsSpan(utf8.Length).Fill(JsonSpace);
        return padded;
    }
}
