using System.Diagnostics;
using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncSecretsTests
{
    private static readonly byte[] Salt = new byte[SyncSecrets.SaltBytes];

    [Fact]
    public void NewRecoveryKey_WhenGenerated_ThenFourteenGroupsOfFourCrockfordCharacters()
    {
        var key = SyncSecrets.NewRecoveryKey();

        var groups = key.Split('-');
        Assert.Equal(14, groups.Length);
        Assert.All(groups, group => Assert.Matches("^[0-9A-HJKMNP-TV-Z]{4}$", group));
        Assert.Equal(SyncSecrets.RecoveryKeyLength, groups.Sum(group => group.Length));
    }

    [Fact]
    public void RecoverySeed_WhenSameKey_ThenSameThirtyTwoByteSeed()
    {
        var key = SyncSecrets.NewRecoveryKey();

        var seed = SyncSecrets.RecoverySeed(key);

        Assert.Equal(SyncSecrets.RecoveryKeyBytes, seed.Length);
        Assert.Equal(seed, SyncSecrets.RecoverySeed(key));
    }

    [Fact]
    public void RecoverySeed_WhenLowercaseWithoutDashesAndConfusableLetters_ThenSameSeed()
    {
        var key = SyncSecrets.NewRecoveryKey();
        var typed = key.Replace("-", " ").Replace('0', 'o').Replace('1', 'l').ToLowerInvariant();

        var seed = SyncSecrets.RecoverySeed(typed);

        Assert.Equal(SyncSecrets.RecoverySeed(key), seed);
    }

    [Fact]
    public void RecoverySeed_WhenOneCharacterMistyped_ThenTypo()
    {
        var key = SyncSecrets.NewRecoveryKey();
        var mistyped = (key[0] == 'A' ? 'B' : 'A') + key[1..];

        var exception = Assert.Throws<SyncException>(() => SyncSecrets.RecoverySeed(mistyped));

        Assert.Equal(SyncMessages.RecoveryKeyTypo, exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABCD-EFGH")]
    [InlineData("UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU-UUUU")]
    public void RecoverySeed_WhenMalformed_ThenTypo(string key)
    {
        var exception = Assert.Throws<SyncException>(() => SyncSecrets.RecoverySeed(key));

        Assert.Equal(SyncMessages.RecoveryKeyTypo, exception.Message);
    }

    [Theory]
    [InlineData(599_999)]
    [InlineData(10_000_001)]
    [InlineData(int.MaxValue)]
    public void PassphraseSeed_WhenIterationsOutOfBounds_ThenRefusedWithoutDerivation(int iterations)
    {
        var watch = Stopwatch.StartNew();

        var exception = Assert.Throws<SyncException>(() => SyncSecrets.PassphraseSeed("une phrase quelconque", Salt, iterations));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
        Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1));
    }

    [Fact]
    public void PassphraseSeed_WhenComposedOrDecomposedForm_ThenSameSeed()
    {
        var composed = SyncSecrets.PassphraseSeed("été", Salt, SyncSecrets.MinPassphraseIterations);

        var decomposed = SyncSecrets.PassphraseSeed("e\u0301te\u0301", Salt, SyncSecrets.MinPassphraseIterations);

        Assert.Equal(composed, decomposed);
    }

    [Fact]
    public void PassphraseSeed_WhenSaltLengthWrong_ThenRefused()
    {
        Assert.Throws<SyncException>(() => SyncSecrets.PassphraseSeed("phrase", new byte[8], SyncSecrets.MinPassphraseIterations));
    }
}
