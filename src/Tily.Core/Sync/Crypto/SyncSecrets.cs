using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncSecrets
{
    public const int PassphraseIterations = 2_000_000;
    public const int MinPassphraseIterations = 600_000;
    public const int MaxPassphraseIterations = 10_000_000;
    public const int SaltBytes = 16;
    public const int SeedBytes = 32;
    public const int RecoveryKeyBytes = 32;
    public const int RecoveryKeyLength = 56;
    public const string RecoveryPurpose = "secours";
    public const string PassphrasePurpose = "phrase";

    private const int RecoveryBodyLength = 52;
    private const int RecoveryCheckLength = 4;
    private static readonly byte[] RecoveryCheckPrefix = Encoding.UTF8.GetBytes("tily-sync/secours/v1");

    public static string NewRecoveryKey()
    {
        var key = RandomNumberGenerator.GetBytes(RecoveryKeyBytes);
        return SyncCrockford.Group(SyncCrockford.Encode(key, RecoveryBodyLength) + CheckOf(key));
    }

    public static byte[] RecoverySeed(string key)
    {
        var normalized = SyncCrockford.Normalize(key ?? string.Empty);
        if (normalized.Length != RecoveryKeyLength)
        {
            throw new SyncException(SyncMessages.RecoveryKeyTypo);
        }

        var seed = SyncCrockford.Decode(normalized[..RecoveryBodyLength], RecoveryKeyBytes);
        if (seed is null || !string.Equals(CheckOf(seed), normalized[RecoveryBodyLength..], StringComparison.Ordinal))
        {
            throw new SyncException(SyncMessages.RecoveryKeyTypo);
        }

        return seed;
    }

    public static byte[] PassphraseSeed(string phrase, byte[] salt, int iterations)
    {
        if (iterations is < MinPassphraseIterations or > MaxPassphraseIterations || salt.Length != SaltBytes)
        {
            throw new SyncException(SyncMessages.Invalid);
        }

        var password = Encoding.UTF8.GetBytes(phrase.Normalize(NormalizationForm.FormC));
        return Rfc2898DeriveBytes.Pbkdf2(password, salt, iterations, HashAlgorithmName.SHA256, SeedBytes);
    }

    public static byte[] NewSalt() => RandomNumberGenerator.GetBytes(SaltBytes);

    private static string CheckOf(byte[] key) =>
        SyncCrockford.Encode(SHA256.HashData([.. RecoveryCheckPrefix, .. key]), RecoveryCheckLength);
}
