using Tily.Core.Sync.Store;
using Xunit;

namespace Tily.Core.Tests.Sync.Store;

public sealed class SyncStoreNamesTests
{
    [Fact]
    public void IsValid_WhenThirtyTwoLowercaseHex_ThenTrue()
    {
        var name = Guid.NewGuid().ToString("N");

        var valid = SyncStoreNames.IsValid(name);

        Assert.True(valid);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("0123456789abcdef0123456789abcde")]
    [InlineData("0123456789abcdef0123456789abcdef0")]
    [InlineData("0123456789ABCDEF0123456789abcdef")]
    [InlineData("0123456789abcdef0123456789abcdeg")]
    [InlineData("0123456789abcdef0123456789abcde\n")]
    [InlineData("0123456789abcdef0123456789abcd.e")]
    [InlineData("０123456789abcdef0123456789abcdef")]
    public void IsValid_WhenNotThirtyTwoLowercaseHex_ThenFalse(string? name)
    {
        var valid = SyncStoreNames.IsValid(name);

        Assert.False(valid);
    }
}
