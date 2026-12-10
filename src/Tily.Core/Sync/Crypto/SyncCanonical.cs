using System.Buffers.Binary;

namespace Tily.Core.Sync.Crypto;

public static class SyncCanonical
{
    private const int LengthBytes = 4;

    public static byte[] Encode(params ReadOnlySpan<byte[]> fields)
    {
        var total = 0;
        foreach (var field in fields)
        {
            total += LengthBytes + field.Length;
        }

        var result = new byte[total];
        var offset = 0;
        foreach (var field in fields)
        {
            BinaryPrimitives.WriteUInt32BigEndian(result.AsSpan(offset), (uint)field.Length);
            field.CopyTo(result, offset + LengthBytes);
            offset += LengthBytes + field.Length;
        }

        return result;
    }
}
