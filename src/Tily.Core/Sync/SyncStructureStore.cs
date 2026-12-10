using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

internal sealed record SyncStructureModel(long SessionVersion, string Structure)
{
    public bool IsValid() => SyncAcceptedModel.IsValidVersion(SessionVersion) && SyncHex.IsHash(Structure);
}

internal sealed class SyncStructureStore(string dataDirectory)
{
    public const string FileName = "structure.json";

    private readonly string _filePath = SyncLocalDirectory.FileIn(dataDirectory, FileName);

    public SyncStructureModel? Load()
    {
        try
        {
            var structure = File.Exists(_filePath) ? JsonSerializer.Deserialize<SyncStructureModel>(File.ReadAllText(_filePath), SessionRepository.JsonOptions) : null;
            return structure is not null && structure.IsValid() ? structure : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Save(long sessionVersion, string? structure)
    {
        var model = new SyncStructureModel(sessionVersion, structure ?? string.Empty);
        if (!model.IsValid())
        {
            Delete();
            return;
        }

        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        AtomicFile.Write(_filePath, JsonSerializer.Serialize(model, SessionRepository.JsonOptions));
    }

    public void Delete()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }
}
