using System.Security.Cryptography;
using System.Text;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncKeyStoreTests : IDisposable
{
    private const string DeviceId = "0123456789abcdef0123456789abcdef";
    private const string FirstKeyId = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private const string SecondKeyId = "bbbbbbbbbbbbbbbbbbbbbbbbbbbbbbbb";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Load_WhenSaved_ThenReturnsSameKeys()
    {
        var store = new SyncKeyStore(_directory);
        var keys = NewKeys();

        store.Save(keys);
        var loaded = store.Load();

        Assert.NotNull(loaded);
        Assert.Equal(
            (keys.DeviceId, Convert.ToHexString(keys.SigningPrivate), Convert.ToHexString(keys.ExchangePrivate), Convert.ToHexString(keys.DataKeys[0].Key)),
            (loaded.DeviceId, Convert.ToHexString(loaded.SigningPrivate), Convert.ToHexString(loaded.ExchangePrivate), Convert.ToHexString(loaded.DataKey(FirstKeyId)!)));
    }

    [Fact]
    public void Save_WhenWritten_ThenStoredUnderTheSyncFolderWithoutClearSecrets()
    {
        var store = new SyncKeyStore(_directory);
        var keys = NewKeys();

        store.Save(keys);
        var stored = File.ReadAllBytes(Path.Combine(_directory, "sync", "device.key"));

        Assert.DoesNotContain(DeviceId, Encoding.UTF8.GetString(stored));
        Assert.DoesNotContain(Convert.ToBase64String(keys.SigningPrivate), Encoding.UTF8.GetString(stored));
    }

    [Fact]
    public void Exists_WhenNothingSaved_ThenFalseAndLoadNull()
    {
        var store = new SyncKeyStore(_directory);

        var exists = store.Exists;

        Assert.False(exists);
        Assert.Null(store.Load());
    }

    [Fact]
    public void Load_WhenFileUnreadable_ThenNull()
    {
        var store = new SyncKeyStore(_directory);
        store.Save(NewKeys());
        File.WriteAllBytes(store.FilePath, [1, 2, 3]);

        var loaded = store.Load();

        Assert.Null(loaded);
    }

    [Fact]
    public void Load_WhenProtectedContentInvalid_ThenNull()
    {
        var store = new SyncKeyStore(_directory);
        SyncProtectedFile.Write(store.FilePath, Encoding.UTF8.GetBytes("""{ "deviceId": "..\\x", "signingPrivate": "AQ==", "exchangePrivate": "AQ==", "dataKeys": [] }"""), "device");

        var loaded = store.Load();

        Assert.Null(loaded);
    }

    [Fact]
    public void Save_WhenDataKeyHasWrongLength_ThenRefusesInFrench()
    {
        var store = new SyncKeyStore(_directory);
        var keys = NewKeys() with { DataKeys = [new SyncStoredDataKeyModel(FirstKeyId, [1, 2, 3])] };

        var exception = Assert.Throws<ArgumentException>(() => store.Save(keys));

        Assert.StartsWith("Clés de synchronisation de ce PC invalides", exception.Message);
        Assert.False(store.Exists);
    }

    [Fact]
    public void ForgetDataKeys_WhenSaved_ThenKeepsDeviceKeysOnly()
    {
        var store = new SyncKeyStore(_directory);
        store.Save(NewKeys().WithDataKey(SecondKeyId, RandomNumberGenerator.GetBytes(32)));

        store.ForgetDataKeys();
        var loaded = store.Load();

        Assert.Equal((DeviceId, 0), (loaded?.DeviceId, loaded?.DataKeys.Count));
    }

    [Fact]
    public void Delete_WhenSaved_ThenRemovesFile()
    {
        var store = new SyncKeyStore(_directory);
        store.Save(NewKeys());

        store.Delete();

        Assert.False(store.Exists);
    }

    [Fact]
    public void Delete_WhenFolderMissing_ThenNoError()
    {
        var store = new SyncKeyStore(_directory);

        var exception = Record.Exception(store.Delete);

        Assert.Null(exception);
    }

    [Fact]
    public void WithDataKey_WhenMoreThanMax_ThenKeepsMostRecent()
    {
        var keys = NewKeys();

        for (var index = 0; index < SyncDeviceKeysModel.MaxDataKeys + 5; index++)
        {
            keys = keys.WithDataKey(index.ToString("x32"), RandomNumberGenerator.GetBytes(32));
        }

        Assert.Equal((SyncDeviceKeysModel.MaxDataKeys, (SyncDeviceKeysModel.MaxDataKeys + 4).ToString("x32"), true), (keys.DataKeys.Count, keys.DataKeys[^1].Id, keys.IsValid()));
    }

    private static SyncDeviceKeysModel NewKeys() =>
        new(DeviceId, RandomNumberGenerator.GetBytes(138), RandomNumberGenerator.GetBytes(138), [new SyncStoredDataKeyModel(FirstKeyId, RandomNumberGenerator.GetBytes(32))]);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
