using Tily.Core.Sync;
using Tily.Core.Sync.Store;
using Xunit;

namespace Tily.Core.Tests.Sync.Store;

public sealed class FolderSyncStoreTests : IDisposable
{
    private const string Name = "0123456789abcdef0123456789abcdef";
    private const string OtherName = "fedcba9876543210fedcba9876543210";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task ReadAsync_WhenCreated_ThenReturnsContent()
    {
        var store = new FolderSyncStore(_directory);

        var file = await store.CreateAsync(Name, [1, 2, 3], CancellationToken.None);
        var content = await store.ReadAsync(file, 3, CancellationToken.None);

        Assert.Equal((Name, 3L, "010203"), (file.Name, file.Size, Convert.ToHexString(content!)));
    }

    [Fact]
    public async Task CreateAsync_WhenSameNameTwice_ThenKeepsBothFilesWithDistinctIds()
    {
        var store = new FolderSyncStore(_directory);

        var first = await store.CreateAsync(Name, [1], CancellationToken.None);
        var second = await store.CreateAsync(Name, [2], CancellationToken.None);
        var listing = await store.ListAsync(CancellationToken.None);

        Assert.NotEqual(first.Id, second.Id);
        Assert.Equal(new[] { first.Id, second.Id }.Order(), listing.Where(file => file.Name == Name).Select(file => file.Id).Order());
    }

    [Fact]
    public async Task CreateAsync_WhenCreated_ThenIdIsThirtyTwoLowercaseHex()
    {
        var store = new FolderSyncStore(_directory);

        var file = await store.CreateAsync(Name, [1], CancellationToken.None);

        Assert.True(SyncStoreNames.IsValid(file.Id));
    }

    [Theory]
    [InlineData("..\\evil")]
    [InlineData("0123456789ABCDEF0123456789ABCDEF")]
    [InlineData("registre")]
    public async Task CreateAsync_WhenNameInvalid_ThenRefusesInFrench(string name)
    {
        var store = new FolderSyncStore(_directory);

        var exception = await Assert.ThrowsAsync<ArgumentException>(() => store.CreateAsync(name, [1], CancellationToken.None));

        Assert.StartsWith("Nom de fichier de synchronisation invalide.", exception.Message);
        Assert.Empty(Directory.GetFiles(_directory));
    }

    [Fact]
    public async Task ListAsync_WhenForeignFilesPresent_ThenIgnoresThem()
    {
        var store = new FolderSyncStore(_directory);
        var file = await store.CreateAsync(Name, [1], CancellationToken.None);
        File.WriteAllText(Path.Combine(_directory, "notes.txt"), "x");
        File.WriteAllText(Path.Combine(_directory, Name + ".pas-un-id"), "x");
        File.WriteAllText(Path.Combine(_directory, Name + "." + OtherName + ".tmp"), "x");
        File.WriteAllText(Path.Combine(_directory, Name.ToUpperInvariant() + "." + OtherName), "x");

        var listing = await store.ListAsync(CancellationToken.None);

        Assert.Equal([file], listing);
    }

    [Fact]
    public async Task ReadAsync_WhenLargerThanMax_ThenRefusesAsTooLarge()
    {
        var store = new FolderSyncStore(_directory);
        var file = await store.CreateAsync(Name, new byte[200_000], CancellationToken.None);

        var exception = await Assert.ThrowsAsync<SyncException>(() => store.ReadAsync(file, 199_999, CancellationToken.None));

        Assert.Equal(SyncMessages.TooLarge, exception.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenListedSizeLies_ThenStillBoundsTheRead()
    {
        var store = new FolderSyncStore(_directory);
        var file = await store.CreateAsync(Name, new byte[100], CancellationToken.None);

        var exception = await Assert.ThrowsAsync<SyncException>(() => store.ReadAsync(file with { Size = 1 }, 99, CancellationToken.None));

        Assert.Equal(SyncMessages.TooLarge, exception.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenDeleted_ThenNull()
    {
        var store = new FolderSyncStore(_directory);
        var file = await store.CreateAsync(Name, [1], CancellationToken.None);
        await store.DeleteAsync(file.Id, CancellationToken.None);

        var content = await store.ReadAsync(file, 10, CancellationToken.None);

        Assert.Null(content);
    }

    [Fact]
    public async Task ReadAsync_WhenIdIsAPath_ThenNull()
    {
        var store = new FolderSyncStore(_directory);
        await store.CreateAsync(Name, [1], CancellationToken.None);

        var content = await store.ReadAsync(new SyncRemoteFileModel("..\\..\\x", Name, 1), 10, CancellationToken.None);

        Assert.Null(content);
    }

    [Fact]
    public async Task DeleteAsync_WhenAbsent_ThenNoError()
    {
        var store = new FolderSyncStore(_directory);

        var exception = await Record.ExceptionAsync(() => store.DeleteAsync(OtherName, CancellationToken.None));

        Assert.Null(exception);
    }

    [Fact]
    public async Task DeleteAsync_WhenTwoFilesShareAName_ThenDeletesOnlyTheGivenId()
    {
        var store = new FolderSyncStore(_directory);
        var first = await store.CreateAsync(Name, [1], CancellationToken.None);
        var second = await store.CreateAsync(Name, [2], CancellationToken.None);

        await store.DeleteAsync(first.Id, CancellationToken.None);

        Assert.Equal([second], await store.ListAsync(CancellationToken.None));
    }

    [Fact]
    public async Task DeleteAllAsync_WhenFilesPresent_ThenEmptiesTheStoreButKeepsForeignFiles()
    {
        var store = new FolderSyncStore(_directory);
        await store.CreateAsync(Name, [1], CancellationToken.None);
        await store.CreateAsync(OtherName, [2], CancellationToken.None);
        File.WriteAllText(Path.Combine(_directory, "notes.txt"), "x");

        await store.DeleteAllAsync(CancellationToken.None);

        Assert.Equal((0, true), ((await store.ListAsync(CancellationToken.None)).Count, File.Exists(Path.Combine(_directory, "notes.txt"))));
    }

    [Fact]
    public async Task CreateAsync_WhenFileExists_ThenNeverRewritesItInPlace()
    {
        var store = new FolderSyncStore(_directory);
        var first = await store.CreateAsync(Name, [1], CancellationToken.None);

        await store.CreateAsync(Name, [2], CancellationToken.None);

        Assert.Equal(new byte[] { 1 }, await store.ReadAsync(first, 10, CancellationToken.None));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
