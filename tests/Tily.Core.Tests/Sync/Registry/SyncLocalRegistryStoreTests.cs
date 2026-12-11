using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Registry;

public sealed class SyncLocalRegistryStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));
    private readonly SyncLocalRegistryStore _store;

    public SyncLocalRegistryStoreTests()
    {
        _store = new SyncLocalRegistryStore(_directory);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    [Fact]
    public void Load_WhenSaved_ThenSameChain()
    {
        var fixture = SyncRegistryFixture.Genesis(new SyncTestDevice("PC-BUREAU"));
        fixture.Pair(fixture.Members[0], new SyncTestDevice("PORTABLE"));
        var registry = fixture.Local();

        _store.Save(registry);
        var loaded = _store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(registry.Entries, loaded.Entries);
        Assert.Equal(registry.Endorsements, loaded.Endorsements);
        Assert.Equal(registry.HeadHash, loaded.HeadHash);
    }

    [Fact]
    public void Load_WhenSavedChainVerified_ThenTrustedAnchorAccepted()
    {
        var fixture = SyncRegistryFixture.Genesis(new SyncTestDevice("PC-BUREAU"));
        _store.Save(fixture.Local());

        var result = SyncRegistryChain.VerifyFromTrusted(fixture.File, _store.Load()!, fixture.Keys);

        Assert.True(result.IsValid, result.Error);
    }

    [Fact]
    public void Load_WhenMissing_ThenNull()
    {
        Assert.Null(_store.Load());
    }

    [Theory]
    [InlineData("{")]
    [InlineData("{}")]
    [InlineData("""{"entries":[],"endorsements":[],"headHash":"x"}""")]
    public void Load_WhenUnreadable_ThenNull(string content)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_store.FilePath)!);
        File.WriteAllText(_store.FilePath, content);

        Assert.Null(_store.Load());
    }

    [Fact]
    public void Delete_WhenSaved_ThenFileRemoved()
    {
        _store.Save(SyncRegistryFixture.Genesis(new SyncTestDevice("PC-BUREAU")).Local());

        _store.Delete();

        Assert.False(File.Exists(_store.FilePath));
    }
}
