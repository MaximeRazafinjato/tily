using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Stats;

public sealed class StatsFileModel
{
    public Dictionary<StatKind, long> Counters { get; set; } = [];
    public string? LastDay { get; set; }
    public int Streak { get; set; }
    public Dictionary<string, DateTime> Unlocked { get; set; } = [];
    public List<string> Unseen { get; set; } = [];
    public List<string> Sessions { get; set; } = [];
    public List<string> Subagents { get; set; } = [];
    public WinterStatsFileModel Winter { get; set; } = new();
}

public sealed class StatsRepository
{
    public const string FileName = "stats.json";

    private bool _writable = true;

    public StatsRepository(string dataDirectory)
    {
        FilePath = Path.Combine(dataDirectory, FileName);
    }

    public string FilePath { get; }

    public StatsFileModel Load()
    {
        if (!File.Exists(FilePath))
        {
            return new StatsFileModel();
        }

        try
        {
            var stats = JsonSerializer.Deserialize<StatsFileModel>(File.ReadAllText(FilePath), SessionRepository.JsonOptions) ?? new StatsFileModel();
            stats.Counters.Remove(LenientStringEnumConverter<StatKind>.Unknown);
            return stats;
        }
        catch (JsonException)
        {
            Quarantine();
            return new StatsFileModel();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _writable = false;
            return new StatsFileModel();
        }
    }

    public void Save(StatsFileModel stats)
    {
        if (!_writable)
        {
            return;
        }

        try
        {
            AtomicFile.Write(FilePath, JsonSerializer.Serialize(stats, SessionRepository.JsonOptions));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }

    private void Quarantine()
    {
        try
        {
            CorruptedFiles.Quarantine(FilePath);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _writable = false;
        }
    }
}
