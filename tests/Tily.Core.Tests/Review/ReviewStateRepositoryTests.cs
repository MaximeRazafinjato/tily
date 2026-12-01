using Tily.Core.Review;
using Xunit;

namespace Tily.Core.Tests.Review;

public sealed class ReviewStateRepositoryTests : IDisposable
{
    private const string Root = @"C:\dépôts\client";
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-review-state-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Load_WhenSaved_ThenSeenMarksKept()
    {
        var repository = new ReviewStateRepository(_data);
        repository.Save(new ReviewStateModel(Root, "feat/x") { Seen = new Dictionary<string, string> { ["src/App.tsx"] = "abc" } });

        var state = new ReviewStateRepository(_data).Load(Root, "feat/x");

        Assert.Equal("abc", state.Seen["src/App.tsx"]);
    }

    [Fact]
    public void Load_WhenOtherBranch_ThenEmptyState()
    {
        var repository = new ReviewStateRepository(_data);
        repository.Save(new ReviewStateModel(Root, "feat/x") { Seen = new Dictionary<string, string> { ["a"] = "b" } });

        var state = repository.Load(Root, "feat/y");

        Assert.Empty(state.Seen);
    }

    [Fact]
    public void Load_WhenFileUnreadable_ThenEmptyState()
    {
        Directory.CreateDirectory(Path.Combine(_data, "reviews"));
        File.WriteAllText(Path.Combine(_data, "reviews", ReviewStateRepository.Key(Root, "feat/x") + ".json"), "{ \"seen\": ");

        var state = new ReviewStateRepository(_data).Load(Root, "feat/x");

        Assert.Empty(state.Seen);
    }

    public void Dispose()
    {
        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, true);
        }
    }
}
