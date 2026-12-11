using Tily.Core.Sync;
using Tily.Core.Sync.Crypto;
using Xunit;

namespace Tily.Core.Tests.Sync.Crypto;

public sealed class SyncContentKeysTests
{
    private readonly byte[] _dataKey = SyncKeys.NewDataKey();

    [Fact]
    public void FileNameOf_WhenCategories_ThenDistinctOpaqueNames()
    {
        var names = SyncCategories.All.Select(category => SyncContentKeys.FileNameOf(_dataKey, category)).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(names, name => Assert.True(SyncHex.IsId(name)));
    }

    [Fact]
    public void FileNameOf_WhenOtherDataKey_ThenOtherName()
    {
        var name = SyncContentKeys.FileNameOf(_dataKey, SyncCategory.Session);

        Assert.NotEqual(name, SyncContentKeys.FileNameOf(SyncKeys.NewDataKey(), SyncCategory.Session));
    }

    [Fact]
    public void For_WhenCategoriesDiffer_ThenDifferentKeys()
    {
        var preferences = SyncContentKeys.For(_dataKey, SyncCategory.Preferences);

        Assert.NotEqual(preferences, SyncContentKeys.For(_dataKey, SyncCategory.Session));
        Assert.NotEqual(preferences, SyncContentKeys.Proof(_dataKey));
        Assert.NotEqual(SyncContentKeys.Naming(_dataKey), SyncContentKeys.RegistryNames(_dataKey));
    }
}
