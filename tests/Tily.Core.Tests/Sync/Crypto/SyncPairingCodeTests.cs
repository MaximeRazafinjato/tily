using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncPairingCodeTests
{
    [Fact]
    public void New_WhenGenerated_ThenFourGroupsOfFour()
    {
        var code = SyncPairingCode.New();

        Assert.Matches("^[0-9A-HJKMNP-TV-Z]{4}(-[0-9A-HJKMNP-TV-Z]{4}){3}$", code);
    }

    [Fact]
    public void New_WhenGeneratedTwice_ThenDifferent()
    {
        Assert.NotEqual(SyncPairingCode.New(), SyncPairingCode.New());
    }

    [Theory]
    [InlineData("abcd efgh jkmn pqrs", "ABCD-EFGH-JKMN-PQRS")]
    [InlineData("O1IL-0000-1111-2222", "0111-0000-1111-2222")]
    [InlineData("ABCDEFGHJKMNPQRS", "ABCD-EFGH-JKMN-PQRS")]
    public void Normalize_WhenTypedLoosely_ThenCanonical(string input, string expected)
    {
        Assert.Equal(expected, SyncPairingCode.Normalize(input));
    }

    [Theory]
    [InlineData("")]
    [InlineData("ABCD-EFGH-JKMN")]
    [InlineData("ABCD-EFGH-JKMN-PQRU")]
    [InlineData("ABCD-EFGH-JKMN-PQRS-T")]
    public void Normalize_WhenInvalid_ThenNull(string input)
    {
        Assert.Null(SyncPairingCode.Normalize(input));
    }

    [Fact]
    public void Derive_WhenSameCodeTypedDifferently_ThenSameKeysAndNames()
    {
        var code = SyncPairingCode.New();

        var first = SyncPairingCode.Derive(code);
        var second = SyncPairingCode.Derive(code.ToLowerInvariant().Replace("-", ""));

        Assert.Equal(first.MacKey, second.MacKey);
        Assert.Equal(first.DepositName, second.DepositName);
    }

    [Fact]
    public void Derive_WhenDerived_ThenDistinctKeysAndStoreNames()
    {
        var keys = SyncPairingCode.Derive(SyncPairingCode.New());

        Assert.NotEqual(keys.MacKey, keys.NameKey);
        Assert.NotEqual(keys.DepositName, keys.ReplyName);
        Assert.True(SyncHex.IsId(keys.DepositName));
        Assert.True(SyncHex.IsId(keys.ReplyName));
    }

    [Fact]
    public void Derive_WhenInvalidCode_ThenFrenchRefusal()
    {
        var exception = Assert.Throws<SyncException>(() => SyncPairingCode.Derive("abc"));

        Assert.Equal(SyncMessages.InvalidPairingCode, exception.Message);
    }
}
