using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Registry;

public sealed class SyncLocalRegistryStore
{
    public const string DirectoryName = "sync";
    public const string FileName = "registry.json";

    private readonly string _filePath;

    public SyncLocalRegistryStore(string dataDirectory)
    {
        _filePath = Path.Combine(dataDirectory, DirectoryName, FileName);
    }

    public string FilePath => _filePath;

    public SyncLocalRegistryModel? Load()
    {
        if (!File.Exists(_filePath))
        {
            return null;
        }

        try
        {
            var registry = JsonSerializer.Deserialize<SyncLocalRegistryModel>(File.ReadAllText(_filePath), SessionRepository.JsonOptions);
            return IsWellFormed(registry) ? registry : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Save(SyncLocalRegistryModel registry)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        AtomicFile.Write(_filePath, JsonSerializer.Serialize(registry, SessionRepository.JsonOptions));
    }

    public void Delete()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }

    private static bool IsWellFormed(SyncLocalRegistryModel? registry) =>
        registry is { Entries: { Count: > 0 and <= SyncRegistryChain.MaxEntries } entries, Endorsements: not null }
        && SyncHex.IsHash(registry.HeadHash)
        && (registry.ReportedHash is null || SyncHex.IsHash(registry.ReportedHash))
        && entries.All(entry => entry is { Payload: not null, Signature: not null })
        && registry.Endorsements.All(endorsement => endorsement is { Kind: not null, Signature: not null });
}
