using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncBackupStoreTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new(new DateTimeOffset(2026, 12, 10, 9, 30, 15, 250, TimeSpan.Zero));

    public SyncBackupStoreTests() => Directory.CreateDirectory(Path.Combine(_directory, PaneTextRepository.DirectoryName));

    [Fact]
    public void Create_WhenDataFilesExist_ThenCopiesSettingsSessionAndText()
    {
        WriteDataFiles();
        var store = new SyncBackupStore(_directory, _time);

        var backup = store.Create("Avant réception", [SyncCategory.Session, SyncCategory.Preferences], SyncQuarantineModel.Empty);
        var content = store.Read(backup.Id);

        Assert.Equal(
            ("20261210-093015-250", "Avant réception", "preferences,session", 4, "ws-1", "texte du pane"),
            (backup.Id, content.Backup.Reason, string.Join(",", content.Backup.Categories.Select(SyncCategories.Id)), content.SettingsFiles.Count, content.Session?.Workspaces.Single().Id, content.Text["pane-1"]));
    }

    [Fact]
    public void Create_WhenSettingsFileAltered_ThenBackupKeepsOriginalBytes()
    {
        WriteDataFiles();
        var store = new SyncBackupStore(_directory, _time);
        var original = File.ReadAllBytes(Path.Combine(_directory, "appearance.json"));

        var backup = store.Create("Avant réception", [SyncCategory.Preferences], SyncQuarantineModel.Empty);
        File.WriteAllText(Path.Combine(_directory, "appearance.json"), """{ "fontSize": 30 }""");

        Assert.Equal(original, store.Read(backup.Id).SettingsFiles["appearance.json"]);
    }

    [Fact]
    public void Create_WhenNoDataFile_ThenBackupIsEmptyButListed()
    {
        var store = new SyncBackupStore(_directory, _time);

        var backup = store.Create("Avant restauration", [], SyncQuarantineModel.Empty);
        var content = store.Read(backup.Id);

        Assert.Equal((0, (SessionModel?)null, 0, 1), (content.SettingsFiles.Count, content.Session, content.Text.Count, store.List().Count));
    }

    [Fact]
    public void Create_WhenMoreThanKept_ThenPurgesOldestAndListsNewestFirst()
    {
        var store = new SyncBackupStore(_directory, _time);
        var ids = new List<string>();

        for (var index = 0; index < SyncBackupStore.Kept + 3; index++)
        {
            ids.Add(store.Create($"Sauvegarde {index}", [], SyncQuarantineModel.Empty).Id);
            _time.Advance(TimeSpan.FromMinutes(1));
        }

        Assert.Equal(ids.TakeLast(SyncBackupStore.Kept).Reverse(), store.List().Select(backup => backup.Id));
        Assert.Equal(SyncBackupStore.Kept, Directory.GetDirectories(store.DirectoryPath).Length);
    }

    [Fact]
    public void Create_WhenSameMillisecond_ThenGivesDistinctOrderedIds()
    {
        var store = new SyncBackupStore(_directory, _time);

        var first = store.Create("Premier", [], SyncQuarantineModel.Empty);
        var second = store.Create("Second", [], SyncQuarantineModel.Empty);

        Assert.Equal(("20261210-093015-250", "20261210-093015-251", "Second"), (first.Id, second.Id, store.List()[0].Reason));
    }

    [Fact]
    public void Create_WhenClockWentBack_ThenStillNewestFirst()
    {
        var store = new SyncBackupStore(_directory, _time);
        store.Create("Avant", [], SyncQuarantineModel.Empty);
        _time.Advance(TimeSpan.FromHours(-1));

        var backup = store.Create("Après", [], SyncQuarantineModel.Empty);

        Assert.Equal(backup.Id, store.List()[0].Id);
    }

    [Fact]
    public void Create_WhenTextExceedsLimit_ThenKeepsMostRecentAndMarksOmitted()
    {
        var textDirectory = Path.Combine(_directory, PaneTextRepository.DirectoryName);
        File.WriteAllText(Path.Combine(textDirectory, "ancien.txt"), new string('a', 600));
        File.SetLastWriteTimeUtc(Path.Combine(textDirectory, "ancien.txt"), DateTime.UtcNow.AddHours(-1));
        File.WriteAllText(Path.Combine(textDirectory, "recent.txt"), new string('b', 600));
        var store = new SyncBackupStore(_directory, _time, 1000);

        var backup = store.Create("Avant réception", [SyncCategory.Text], SyncQuarantineModel.Empty);
        var content = store.Read(backup.Id);

        Assert.Equal((true, true, "recent"), (backup.TextOmitted, store.List()[0].TextOmitted, content.Text.Keys.Single()));
    }

    [Fact]
    public void Create_WhenTextFileNameIsNotAPaneId_ThenIgnoresIt()
    {
        File.WriteAllText(Path.Combine(_directory, PaneTextRepository.DirectoryName, "pas un id.txt"), "x");
        var store = new SyncBackupStore(_directory, _time);

        var backup = store.Create("Avant réception", [], SyncQuarantineModel.Empty);

        Assert.Empty(store.Read(backup.Id).Text);
    }

    [Fact]
    public void Read_WhenCreatedWithQuarantine_ThenReturnsItRestrictedToSavedSession()
    {
        WriteDataFiles();
        var store = new SyncBackupStore(_directory, _time);
        var quarantine = new SyncQuarantineModel { Workspaces = ["ws-1", "ws-absent"], TextPanes = ["pane-absent"] };

        var backup = store.Create("Avant réception", [SyncCategory.Session], quarantine);
        var restored = store.Read(backup.Id).Quarantine;

        Assert.Equal(("ws-1", 1), (restored.Workspaces.Single(), restored.Count));
    }

    [Theory]
    [InlineData("{ pas du json")]
    [InlineData("""{ "workspaces": [ { "id": "ws-1", "name": "W", "active": "tab-1", "tabs": [ { "id": "tab-1", "name": "T", "active": "..\\x", "tree": { "pane": { "id": "..\\x", "path": "C:\\", "shell": "powershell" } } } ] } ], "active": "ws-1" }""")]
    public void Read_WhenBackupSessionInvalid_ThenSessionNullAndNoQuarantine(string sessionJson)
    {
        File.WriteAllText(Path.Combine(_directory, SyncBackupStore.SessionFileName), sessionJson);
        var store = new SyncBackupStore(_directory, _time);

        var backup = store.Create("Avant réception", [SyncCategory.Session], new SyncQuarantineModel { Workspaces = ["ws-1"] });
        var content = store.Read(backup.Id);

        Assert.Equal(((SessionModel?)null, true), (content.Session, content.Quarantine.IsEmpty));
    }

    [Theory]
    [InlineData("..\\..\\session")]
    [InlineData("20261210-093015")]
    [InlineData("20261310-093015-250")]
    [InlineData("20261210-093015-250 ")]
    public void Read_WhenIdInvalidOrUnknown_ThenRefusesInFrench(string id)
    {
        var store = new SyncBackupStore(_directory, _time);
        store.Create("Avant réception", [], SyncQuarantineModel.Empty);

        var exception = Assert.Throws<SyncException>(() => store.Read(id));

        Assert.Equal("Configuration sauvegardée introuvable.", exception.Message);
    }

    [Fact]
    public void List_WhenManifestCorrupted_ThenSkipsThatBackup()
    {
        var store = new SyncBackupStore(_directory, _time);
        var backup = store.Create("Avant réception", [], SyncQuarantineModel.Empty);
        File.WriteAllText(Path.Combine(store.DirectoryPath, backup.Id, SyncBackupStore.ManifestFileName), "{ pas du json");

        var backups = store.List();

        Assert.Empty(backups);
    }

    private void WriteDataFiles()
    {
        foreach (var fileName in SyncBackupStore.SettingsFileNames)
        {
            File.WriteAllText(Path.Combine(_directory, fileName), $$"""{ "fichier": "{{fileName}}" }""");
        }

        var session = SessionFactory.Initial();
        session.Workspaces[0].Id = "ws-1";
        session.Active = "ws-1";
        File.WriteAllText(Path.Combine(_directory, SyncBackupStore.SessionFileName), JsonSerializer.Serialize(session, SessionRepository.JsonOptions));
        File.WriteAllText(Path.Combine(_directory, PaneTextRepository.DirectoryName, "pane-1.txt"), "texte du pane");
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
