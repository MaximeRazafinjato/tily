using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Season;

public sealed class SeasonRepository
{
    public const string FileName = "season.json";

    private bool _writable = true;

    public SeasonRepository(string dataDirectory)
    {
        FilePath = Path.Combine(dataDirectory, FileName);
    }

    public string FilePath { get; }

    public SeasonFileModel Load()
    {
        if (!File.Exists(FilePath))
        {
            return new SeasonFileModel();
        }

        try
        {
            return JsonSerializer.Deserialize<SeasonFileModel>(File.ReadAllText(FilePath), SessionRepository.JsonOptions) ?? new SeasonFileModel();
        }
        catch (JsonException)
        {
            Quarantine();
            return new SeasonFileModel();
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _writable = false;
            return new SeasonFileModel();
        }
    }

    public void Save(SeasonFileModel season)
    {
        if (!_writable)
        {
            return;
        }

        try
        {
            AtomicFile.Write(FilePath, JsonSerializer.Serialize(season, SessionRepository.JsonOptions));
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
