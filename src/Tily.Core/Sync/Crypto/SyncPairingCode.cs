using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncPairingCode
{
    public const int CodeBytes = 10;
    public const int CodeLength = 16;
    public const int Iterations = 200_000;
    public const int KeyBytes = 32;

    private static readonly byte[] Salt = Encoding.UTF8.GetBytes("tily-sync/appairage/v1");

    public static string New() => SyncCrockford.Group(SyncCrockford.Encode(RandomNumberGenerator.GetBytes(CodeBytes), CodeLength));

    public static string? Normalize(string input)
    {
        var normalized = SyncCrockford.Normalize(input ?? string.Empty);
        return normalized.Length == CodeLength && SyncCrockford.Decode(normalized, CodeBytes) is not null
            ? SyncCrockford.Group(normalized)
            : null;
    }

    public static SyncPairingKeysModel Derive(string code)
    {
        var normalized = Normalize(code) ?? throw new SyncException(SyncMessages.InvalidPairingCode);
        var material = Rfc2898DeriveBytes.Pbkdf2(Encoding.UTF8.GetBytes(normalized), Salt, Iterations, HashAlgorithmName.SHA256, 3 * KeyBytes);
        var locatorKey = material[(2 * KeyBytes)..];
        return new SyncPairingKeysModel(
            material[..KeyBytes],
            material[KeyBytes..(2 * KeyBytes)],
            NameOf(locatorKey, "depot"),
            NameOf(locatorKey, "reponse"));
    }

    private static string NameOf(byte[] locatorKey, string role) =>
        SyncHex.IdOf(HMACSHA256.HashData(locatorKey, Encoding.UTF8.GetBytes(role)));
}
