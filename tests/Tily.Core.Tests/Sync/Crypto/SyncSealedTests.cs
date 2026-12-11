using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncSealedTests
{
    private readonly byte[] _key = SyncKeys.NewDataKey();

    [Fact]
    public void Open_WhenSealedWithSameKeyAndData_ThenRoundTrips()
    {
        var sealedText = SyncSealed.Seal(_key, "PORTABLE"u8, "aad"u8);

        var opened = SyncSealed.Open(_key, sealedText, "aad"u8, 100);

        Assert.Equal("PORTABLE"u8.ToArray(), opened);
    }

    [Fact]
    public void Open_WhenOtherAssociatedData_ThenUndecryptable()
    {
        var sealedText = SyncSealed.Seal(_key, "PORTABLE"u8, "aad"u8);

        var exception = Assert.Throws<SyncException>(() => SyncSealed.Open(_key, sealedText, "autre"u8, 100));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    [Fact]
    public void Open_WhenLargerThanMax_ThenUndecryptable()
    {
        var sealedText = SyncSealed.Seal(_key, new byte[200], "aad"u8);

        Assert.Throws<SyncException>(() => SyncSealed.Open(_key, sealedText, "aad"u8, 100));
    }

    [Fact]
    public void Open_WhenTooShort_ThenUndecryptable()
    {
        Assert.Throws<SyncException>(() => SyncSealed.Open(_key, Convert.ToBase64String(new byte[10]), "aad"u8, 100));
    }
}
