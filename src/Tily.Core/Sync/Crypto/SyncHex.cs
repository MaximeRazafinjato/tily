using System.Security.Cryptography;

namespace Tily.Core.Sync.Crypto;

public static class SyncHex
{
    public const int IdLength = 32;
    public const int HashLength = 64;
    public const int IdBytes = 16;

    public static bool IsId(string? value) => IsLowerHex(value, IdLength);

    public static bool IsHash(string? value) => IsLowerHex(value, HashLength);

    public static string Hash(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(SHA256.HashData(data));

    public static string IdOf(ReadOnlySpan<byte> data) => Convert.ToHexStringLower(data[..IdBytes]);

    public static byte[] IdBytesOf(string id) =>
        IsId(id) ? Convert.FromHexString(id) : throw new SyncException(SyncMessages.Invalid);

    private static bool IsLowerHex(string? value, int length) =>
        value is not null && value.Length == length && value.All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');
}
