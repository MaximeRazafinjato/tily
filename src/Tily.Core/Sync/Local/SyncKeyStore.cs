using System.Security.Cryptography;
using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

public sealed class SyncKeyStore
{
    public const string FileName = "device.key";
    private const string Purpose = "device";

    public SyncKeyStore(string dataDirectory) => FilePath = SyncLocalDirectory.FileIn(dataDirectory, FileName);

    public string FilePath { get; }

    public bool Exists => File.Exists(FilePath);

    public SyncDeviceKeysModel? Load()
    {
        var plain = SyncProtectedFile.Read(FilePath, Purpose);
        if (plain is null)
        {
            return null;
        }

        try
        {
            var keys = JsonSerializer.Deserialize<SyncDeviceKeysModel>(plain, SessionRepository.JsonOptions);
            return keys is not null && keys.IsValid() ? keys : null;
        }
        catch (JsonException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public void Save(SyncDeviceKeysModel keys)
    {
        if (!keys.IsValid())
        {
            throw new ArgumentException("Clés de synchronisation de ce PC invalides : rien n'a été enregistré.", nameof(keys));
        }

        var plain = JsonSerializer.SerializeToUtf8Bytes(keys, SessionRepository.JsonOptions);
        try
        {
            SyncProtectedFile.Write(FilePath, plain, Purpose);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public void ForgetDataKeys()
    {
        if (Load() is { } keys)
        {
            Save(keys with { DataKeys = [] });
        }
    }

    public void Delete()
    {
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }
}
