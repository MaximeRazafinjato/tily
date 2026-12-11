using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

internal sealed record SyncStructureModel(long SessionVersion, string Structure)
{
    public Dictionary<string, long> Carried { get; init; } = new(StringComparer.Ordinal);

    public bool IsValid() => SyncAcceptedModel.IsValidVersion(SessionVersion) && SyncHex.IsHash(Structure) && Carried is not null;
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
        var model = new SyncStructureModel(sessionVersion, structure ?? string.Empty) { Carried = Load()?.Carried ?? new(StringComparer.Ordinal) };
        if (!model.IsValid())
        {
            Delete();
            return;
        }

        Write(model);
    }

    public long? CarriedBy(SyncCategory category) =>
        Load() is { } structure && structure.Carried.TryGetValue(SyncCategories.Id(category), out var sessionVersion) ? sessionVersion : null;

    public void Carry(IEnumerable<SyncCategory> categories, long sessionVersion)
    {
        if (Load() is not { } structure || !SyncAcceptedModel.IsValidVersion(sessionVersion))
        {
            return;
        }

        var carried = new Dictionary<string, long>(structure.Carried, StringComparer.Ordinal);
        foreach (var category in categories)
        {
            carried[SyncCategories.Id(category)] = sessionVersion;
        }

        Write(structure with { Carried = carried });
    }

    public void Delete()
    {
        if (File.Exists(_filePath))
        {
            File.Delete(_filePath);
        }
    }

    private void Write(SyncStructureModel model)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
        AtomicFile.Write(_filePath, JsonSerializer.Serialize(model, SessionRepository.JsonOptions));
    }
}
