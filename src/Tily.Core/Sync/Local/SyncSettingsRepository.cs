using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

public sealed class SyncSettingsRepository
{
    public const string FileName = "sync.json";

    private readonly string _filePath;

    public SyncSettingsRepository(string directory)
    {
        Directory.CreateDirectory(directory);
        _filePath = Path.Combine(directory, FileName);
    }

    public string FilePath => _filePath;

    public SyncSettingsModel Load()
    {
        if (!File.Exists(_filePath))
        {
            var template = SyncSettingsModel.Default;
            Save(template);
            return template;
        }

        try
        {
            return JsonSerializer.Deserialize<SyncSettingsModel>(File.ReadAllText(_filePath), SessionRepository.JsonOptions)?.Normalized() ?? SyncSettingsModel.Default;
        }
        catch (JsonException)
        {
            return SyncSettingsModel.Default;
        }
    }

    public void Save(SyncSettingsModel settings)
    {
        if (!settings.HasGenesis() && (settings.Accepted?.Count > 0 || settings.Minimum?.Count > 0))
        {
            throw new InvalidOperationException(SyncSettingsModel.MissingGenesisMessage);
        }

        AtomicFile.Write(_filePath, JsonSerializer.Serialize(settings.Normalized(), SessionRepository.JsonOptions));
    }
}
