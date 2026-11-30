using Tily.Core.Settings;
using Xunit;

namespace Tily.Core.Tests.Settings;

public sealed class FeatureFlagsRepositoryTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Load_WhenFileMissing_ThenWritesTemplate()
    {
        var repository = new FeatureFlagsRepository(_directory);

        var flags = repository.Load();

        Assert.Equal((FeatureFlagsModel.Default, true), (flags, File.Exists(repository.FilePath)));
    }

    [Fact]
    public void Load_WhenFileHasRetiredFlag_ThenIgnoresIt()
    {
        var repository = new FeatureFlagsRepository(_directory);
        Directory.CreateDirectory(_directory);
        File.WriteAllText(repository.FilePath, "{ \"companionCosmetics\": false }");

        var flags = repository.Load();

        Assert.Equal(FeatureFlagsModel.Default, flags);
    }

    [Fact]
    public void Load_WhenFileUnreadable_ThenDefaultsWithoutRewriting()
    {
        var repository = new FeatureFlagsRepository(_directory);
        File.WriteAllText(repository.FilePath, "{ pas du json");

        var flags = repository.Load();

        Assert.Equal((FeatureFlagsModel.Default, "{ pas du json"), (flags, File.ReadAllText(repository.FilePath)));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
