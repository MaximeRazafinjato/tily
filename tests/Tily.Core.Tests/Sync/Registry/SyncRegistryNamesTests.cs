using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncRegistryNamesTests
{
    private readonly byte[] _dataKey = SyncKeys.NewDataKey();
    private readonly IReadOnlyList<SyncDeviceNameModel> _names =
    [
        new() { Id = SyncKeys.NewId(), Name = "PC-BUREAU", AddedAt = DateTimeOffset.UnixEpoch, Method = null },
        new() { Id = SyncKeys.NewId(), Name = "PORTABLE", AddedAt = DateTimeOffset.UnixEpoch, Method = "code" }
    ];

    [Fact]
    public void Open_WhenSealedForSequence_ThenSameNames()
    {
        var sealedNames = SyncRegistryNames.Seal(_dataKey, 3, _names);

        var opened = SyncRegistryNames.Open(_dataKey, 3, sealedNames);

        Assert.Equal(_names, opened);
    }

    [Fact]
    public void Open_WhenOtherSequence_ThenUndecryptable()
    {
        var sealedNames = SyncRegistryNames.Seal(_dataKey, 3, _names);

        var exception = Assert.Throws<SyncException>(() => SyncRegistryNames.Open(_dataKey, 4, sealedNames));

        Assert.Equal(SyncMessages.Undecryptable, exception.Message);
    }

    [Fact]
    public void Open_WhenKeyUnknown_ThenNull()
    {
        var sealedNames = SyncRegistryNames.Seal(_dataKey, 3, _names);

        Assert.Null(SyncRegistryNames.Open(null, 3, sealedNames));
    }

    [Fact]
    public void Seal_WhenSealed_ThenNoNameInClear()
    {
        var sealedNames = SyncRegistryNames.Seal(_dataKey, 3, _names);

        Assert.DoesNotContain("PORTABLE", System.Text.Encoding.UTF8.GetString(Convert.FromBase64String(sealedNames)));
    }
}
