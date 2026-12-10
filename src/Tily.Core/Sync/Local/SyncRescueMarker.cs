using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

public sealed class SyncRescueMarker
{
    public const string FileName = "applying.json";

    public SyncRescueMarker(string dataDirectory) => FilePath = SyncLocalDirectory.FileIn(dataDirectory, FileName);

    public string FilePath { get; }

    public void Write(SyncRescueModel rescue)
    {
        if (!rescue.IsValid())
        {
            throw new ArgumentException("Marqueur d'application de la synchronisation invalide : rien n'a été enregistré.", nameof(rescue));
        }

        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        AtomicFile.Write(FilePath, JsonSerializer.Serialize(rescue, SessionRepository.JsonOptions));
    }

    public SyncRescueModel? Read()
    {
        try
        {
            var rescue = File.Exists(FilePath) ? JsonSerializer.Deserialize<SyncRescueModel>(File.ReadAllText(FilePath), SessionRepository.JsonOptions) : null;
            return rescue is not null && rescue.IsValid() ? rescue : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public SyncRescueModel? Advance(SyncRescuePhase phase)
    {
        if (Read() is not { } rescue)
        {
            return null;
        }

        if (phase <= rescue.Phase)
        {
            return rescue;
        }

        var advanced = rescue with { Phase = phase };
        Write(advanced);
        return advanced;
    }

    public SyncRescueModel? CountStartup()
    {
        if (Read() is not { } rescue)
        {
            return null;
        }

        var counted = rescue with { Startups = rescue.Startups + 1 };
        Write(counted);
        return counted;
    }

    public void Delete()
    {
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }
}
