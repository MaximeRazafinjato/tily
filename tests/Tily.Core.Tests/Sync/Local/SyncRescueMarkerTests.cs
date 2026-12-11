using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncRescueMarkerTests : IDisposable
{
    private const string BackupId = "20261210-093015-250";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Read_WhenWritten_ThenStoredUnderTheSyncFolder()
    {
        var marker = new SyncRescueMarker(_directory);

        marker.Write(Sent());

        Assert.Equal((Sent(), true), (marker.Read(), File.Exists(Path.Combine(_directory, "sync", "applying.json"))));
    }

    [Fact]
    public void Advance_WhenPhasesFollow_ThenReachesSaved()
    {
        var marker = new SyncRescueMarker(_directory);
        marker.Write(Sent());

        marker.Advance(SyncRescuePhase.Applied);
        var saved = marker.Advance(SyncRescuePhase.Saved);

        Assert.Equal((SyncRescuePhase.Saved, SyncRescuePhase.Saved), (saved?.Phase, marker.Read()?.Phase));
    }

    [Fact]
    public void Advance_WhenPhaseEarlier_ThenNeverGoesBack()
    {
        var marker = new SyncRescueMarker(_directory);
        marker.Write(Sent() with { Phase = SyncRescuePhase.Saved });

        marker.Advance(SyncRescuePhase.Applied);

        Assert.Equal(SyncRescuePhase.Saved, marker.Read()?.Phase);
    }

    [Fact]
    public void Advance_WhenNoMarker_ThenNothingWritten()
    {
        var marker = new SyncRescueMarker(_directory);

        var advanced = marker.Advance(SyncRescuePhase.Applied);

        Assert.Equal(((SyncRescueModel?)null, false), (advanced, File.Exists(marker.FilePath)));
    }

    [Fact]
    public void CountStartup_WhenStoppedBeforeSave_ThenRescueProposed()
    {
        var marker = new SyncRescueMarker(_directory);
        marker.Write(Sent());
        marker.Advance(SyncRescuePhase.Applied);

        var counted = marker.CountStartup();

        Assert.Equal((1, true), (counted?.Startups, counted?.NeedsRescue));
    }

    [Fact]
    public void CountStartup_WhenSavedAndFirstStartup_ThenStableWithoutRescue()
    {
        var marker = new SyncRescueMarker(_directory);
        marker.Write(Sent() with { Phase = SyncRescuePhase.Saved });

        var counted = marker.CountStartup();

        Assert.Equal((false, true), (counted?.NeedsRescue, counted?.IsStable));
    }

    [Fact]
    public void CountStartup_WhenSecondStartupWithoutStability_ThenRescueProposed()
    {
        var marker = new SyncRescueMarker(_directory);
        marker.Write(Sent() with { Phase = SyncRescuePhase.Saved });
        marker.CountStartup();

        var counted = marker.CountStartup();

        Assert.Equal((2, true), (marker.Read()?.Startups, counted?.NeedsRescue));
    }

    [Theory]
    [InlineData("{ pas du json")]
    [InlineData("""{ "request": 1, "backup": "..\\backups", "at": "2026-12-10T09:00:00Z", "phase": "sent", "startups": 0 }""")]
    [InlineData("""{ "request": 1, "backup": "20261210-093015-250", "at": "2026-12-10T09:00:00Z", "phase": "done", "startups": 0 }""")]
    [InlineData("""{ "request": 1, "backup": "20261210-093015-250", "at": "2026-12-10T09:00:00Z", "phase": "sent", "startups": -1 }""")]
    public void Read_WhenFileInvalid_ThenNull(string json)
    {
        var marker = new SyncRescueMarker(_directory);
        Directory.CreateDirectory(Path.GetDirectoryName(marker.FilePath)!);
        File.WriteAllText(marker.FilePath, json);

        var rescue = marker.Read();

        Assert.Null(rescue);
    }

    [Fact]
    public void Delete_WhenWritten_ThenReadReturnsNull()
    {
        var marker = new SyncRescueMarker(_directory);
        marker.Write(Sent());

        marker.Delete();

        Assert.Null(marker.Read());
    }

    [Fact]
    public void Write_WhenBackupIdInvalid_ThenRefusesInFrench()
    {
        var marker = new SyncRescueMarker(_directory);

        var exception = Assert.Throws<ArgumentException>(() => marker.Write(Sent() with { Backup = "..\\x" }));

        Assert.StartsWith("Marqueur d'application de la synchronisation invalide", exception.Message);
    }

    private static SyncRescueModel Sent() =>
        new(7, BackupId, new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero), SyncRescuePhase.Sent, 0);

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
