using System.Text;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncTokenStoreTests : IDisposable
{
    private const string RefreshToken = "1//jeton-de-rafraichissement-de-test";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Load_WhenSaved_ThenReturnsToken()
    {
        var store = new SyncTokenStore(_directory);

        store.Save(RefreshToken);

        Assert.Equal(RefreshToken, store.Load());
    }

    [Fact]
    public void Save_WhenWritten_ThenFileNeverContainsToken()
    {
        var store = new SyncTokenStore(_directory);

        store.Save(RefreshToken);

        Assert.DoesNotContain("jeton-de-rafraichissement", Encoding.UTF8.GetString(File.ReadAllBytes(Path.Combine(_directory, "sync", "token.key"))));
    }

    [Fact]
    public void Load_WhenDeviceKeyFileCopiedOverToken_ThenNull()
    {
        var keys = new SyncKeyStore(_directory);
        keys.Save(new SyncDeviceKeysModel("0123456789abcdef0123456789abcdef", [1], [2], []));
        var store = new SyncTokenStore(_directory);
        File.Copy(keys.FilePath, store.FilePath);

        var token = store.Load();

        Assert.Null(token);
    }

    [Fact]
    public void Delete_WhenSaved_ThenLoadReturnsNull()
    {
        var store = new SyncTokenStore(_directory);
        store.Save(RefreshToken);

        store.Delete();

        Assert.Null(store.Load());
    }

    [Fact]
    public void Save_WhenEmpty_ThenRefusesInFrench()
    {
        var store = new SyncTokenStore(_directory);

        var exception = Assert.Throws<ArgumentException>(() => store.Save(string.Empty));

        Assert.StartsWith("Jeton Google vide", exception.Message);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
