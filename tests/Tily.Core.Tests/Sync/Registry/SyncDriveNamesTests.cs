using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncDriveNamesTests
{
    [Fact]
    public void Registry_WhenAllSequences_ThenDistinctValidStoreNames()
    {
        var names = Enumerable.Range(0, SyncRegistryChain.MaxEntries).Select(SyncDriveNames.Registry).ToList();

        Assert.Equal(names.Count, names.Distinct().Count());
        Assert.All(names, name => Assert.True(SyncStoreNames.IsValid(name)));
    }

    [Fact]
    public void Keyring_WhenHeadHashDiffers_ThenDifferentName()
    {
        Assert.NotEqual(SyncDriveNames.Keyring(new string('a', 64)), SyncDriveNames.Keyring(new string('b', 64)));
    }

    [Fact]
    public void Registries_WhenListing_ThenOnlyRegistriesFromHighestSequence()
    {
        var listing = new List<SyncRemoteFileModel>
        {
            new("1", SyncDriveNames.Registry(0), 10),
            new("2", SyncDriveNames.Registry(7), 10),
            new("3", SyncDriveNames.Keyring(new string('c', 64)), 10),
            new("4", SyncDriveNames.Registry(7), 10),
            new("5", SyncDriveNames.Registry(SyncRegistryChain.MaxEntries), 10)
        };

        var registries = SyncDriveNames.Registries(listing);

        Assert.Equal([7, 7, 0], registries.Select(registry => registry.Sequence));
    }
}
