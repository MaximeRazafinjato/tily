namespace Tily.Core.Sync.Crypto;

public static class SyncBase64
{
    public static string Encode(ReadOnlySpan<byte> data) => Convert.ToBase64String(data);

    public static byte[] Decode(string? value, int maxBytes)
    {
        if (value is null || value.Length > (maxBytes + 2) / 3 * 4)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        var buffer = new byte[value.Length / 4 * 3];
        if (!Convert.TryFromBase64String(value, buffer, out var written) || written > maxBytes)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        var decoded = buffer[..written];
        return string.Equals(Convert.ToBase64String(decoded), value, StringComparison.Ordinal)
            ? decoded
            : throw new SyncException(SyncMessages.Invalid);
    }

    public static byte[] DecodeExact(string? value, int length)
    {
        var decoded = Decode(value, length);
        return decoded.Length == length ? decoded : throw new SyncException(SyncMessages.Invalid);
    }
}
