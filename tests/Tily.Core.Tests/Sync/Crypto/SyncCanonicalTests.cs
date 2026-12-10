using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncCanonicalTests
{
    [Fact]
    public void Encode_WhenFields_ThenLengthPrefixedBigEndian()
    {
        var encoded = SyncCanonical.Encode([1, 2], [], [3]);

        Assert.Equal([0, 0, 0, 2, 1, 2, 0, 0, 0, 0, 0, 0, 0, 1, 3], encoded);
    }

    [Fact]
    public void Encode_WhenBoundaryMoves_ThenDifferentEncoding()
    {
        var first = SyncCanonical.Encode([1, 2], [3]);

        var second = SyncCanonical.Encode([1], [2, 3]);

        Assert.NotEqual(first, second);
    }
}
