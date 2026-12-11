using System.Text;
using Tily.Core.Agents;
using Tily.Core.Appearance;
using Tily.Core.Git;
using Tily.Core.Settings;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncPreferencesCodecTests : IDisposable
{
    private const string LocalWav = @"C:\Sons\cloche.wav";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    public SyncPreferencesCodecTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void Apply_WhenReceived_ThenWritesSharedFields()
    {
        WriteLocal();

        SyncPreferencesCodec.Apply(Received(), _directory);

        var appearance = new AppearanceSettingsRepository(_directory).Load();
        var notifications = new NotificationSettingsRepository(_directory).Load();
        Assert.Equal(
            (18, "#336699", true, AmbianceFit.Contain, AmbianceGradientType.Radial, "Notification.Mail", false),
            (appearance.FontSize, appearance.Accent, appearance.Ambiance.Enabled, appearance.Ambiance.Background.Fit, appearance.Ambiance.Gradient.Type, notifications.Sound, new GitSettingsRepository(_directory).Load().AutoFetch));
    }

    [Fact]
    public void Apply_WhenReceived_ThenKeepsLocalOnlyAppearanceFields()
    {
        WriteLocal();

        SyncPreferencesCodec.Apply(Received(), _directory);

        var appearance = new AppearanceSettingsRepository(_directory).Load();
        Assert.Equal(
            ("#ff0000", "viking", AmbianceSource.Media, "fond.png"),
            (appearance.ProjectColors["Tily"], appearance.ProjectOutfits["Tily"].Hat, appearance.Ambiance.Background.Source, appearance.Ambiance.Background.MediaPath));
    }

    [Fact]
    public void Apply_WhenSoundsNull_ThenKeepsLocalSounds()
    {
        WriteLocal();
        var received = Received() with { Notifications = Received().Notifications with { Sound = null, DoneSound = null } };

        SyncPreferencesCodec.Apply(received, _directory);

        var notifications = new NotificationSettingsRepository(_directory).Load();
        Assert.Equal((LocalWav, "Notification.SMS"), (notifications.Sound, notifications.DoneSound));
    }

    [Fact]
    public void Export_WhenLocalWavSound_ThenSoundNotShared()
    {
        var payload = SyncPreferencesCodec.Export(LocalAppearance(), LocalNotifications(), GitSettingsModel.Default);

        Assert.Equal((null, "Notification.SMS"), (payload.Notifications.Sound, payload.Notifications.DoneSound));
    }

    [Theory]
    [InlineData("mediaPath")]
    [InlineData("source")]
    [InlineData("projectColors")]
    [InlineData("projectOutfits")]
    [InlineData("cloche")]
    public void Export_WhenLocalOnlyFields_ThenAbsentFromPayload(string localOnly)
    {
        var json = Json(SyncPreferencesCodec.Export(LocalAppearance(), LocalNotifications(), GitSettingsModel.Default));

        Assert.DoesNotContain(localOnly, json, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("\"fit\":\"contain\"", "\"fit\":\"COVER\"")]
    [InlineData("\"fit\":\"contain\"", "\"fit\":\"Contain\"")]
    [InlineData("\"fit\":\"contain\"", "\"fit\":0")]
    [InlineData("\"type\":\"radial\"", "\"type\":\"pyramid\"")]
    [InlineData("\"effect\":\"wave\"", "\"effect\":\"clochettes\"")]
    [InlineData("\"snow\":\"very-light\"", "\"snow\":\"VeryLight\"")]
    [InlineData("\"sound\":\"Notification.Mail\"", "\"sound\":\"C:\\\\Sons\\\\x.wav\"")]
    [InlineData("\"sound\":\"Notification.Mail\"", "\"sound\":\"\\\\\\\\hote\\\\partage\\\\x.wav\"")]
    [InlineData("\"sound\":\"Notification.Mail\"", "\"sound\":\"notification.mail\"")]
    [InlineData("\"doneSound\":\"Notification.SMS\"", "\"doneSound\":\"Notification.SMS \"")]
    [InlineData("\"fontSize\":18", "\"fontSize\":99")]
    [InlineData("\"accent\":\"#336699\"", "\"accent\":\"#369\"")]
    [InlineData("\"accent\":\"#336699\"", "\"accent\":\"#336699 \"")]
    [InlineData("\"accent\":\"#336699\"", "\"accent\":\"rouge\"")]
    [InlineData("\"opacity\":25", "\"opacity\":250")]
    [InlineData("\"fontFamily\":null", "\"fontFamily\":\"\"")]
    [InlineData("\"presets\":[]", "\"presets\":[{\"name\":\"N\\u00E9on\",\"gradient\":{\"colors\":[\"#000000\",\"#ffffff\"],\"type\":\"linear\",\"angle\":0,\"band\":1600,\"duration\":12,\"reverse\":false}}]")]
    [InlineData("\"presets\":[]", "\"presets\":[{\"name\":\"N\\u00E9on\\u200B\",\"gradient\":{\"colors\":[\"#000000\",\"#ffffff\"],\"type\":\"linear\",\"angle\":0,\"band\":1600,\"duration\":12,\"reverse\":false}}]")]
    [InlineData("\"presets\":[]", "\"presets\":[{\"name\":\"A\\u202EB\",\"gradient\":{\"colors\":[\"#000000\",\"#ffffff\"],\"type\":\"linear\",\"angle\":0,\"band\":1600,\"duration\":12,\"reverse\":false}}]")]
    [InlineData("\"presets\":[]", "\"presets\":[{\"name\":\"A\\nB\",\"gradient\":{\"colors\":[\"#000000\",\"#ffffff\"],\"type\":\"linear\",\"angle\":0,\"band\":1600,\"duration\":12,\"reverse\":false}}]")]
    [InlineData("\"fontFamily\":null", "\"fontFamily\":\"Cascadia\\u200BCode\"")]
    [InlineData("\"fontFamily\":null", "\"fontFamily\":\"A\\u202EB\"")]
    [InlineData("\"fontFamily\":null", "\"fontFamily\":\"A\\nB\"")]
    [InlineData("\"background\":{", "\"background\":{\"mediaPath\":\"x.png\",")]
    [InlineData("\"background\":{", "\"background\":{\"source\":\"media\",")]
    [InlineData("\"appearance\":{", "\"appearance\":{\"projectColors\":{},")]
    [InlineData("\"appearance\":{", "\"appearance\":{\"fontSize\":18,")]
    [InlineData("\"git\":{", "\"git\":{\"AutoFetch\":true,")]
    [InlineData("\"format\":1", "\"format\":1,\"shells\":[]")]
    public void Apply_WhenAlteredPayload_ThenRefusedWithoutWriting(string original, string altered)
    {
        WriteLocal();
        var json = Json(Received());
        Assert.Contains(original, json);
        var before = Snapshot();

        var exception = Assert.Throws<SyncException>(() => SyncPreferencesCodec.Apply(SyncJson.Read<SyncPreferencesPayloadModel>(Encoding.UTF8.GetBytes(json.Replace(original, altered))), _directory));

        Assert.Contains(exception.Message, new[] { SyncPreferencesCodec.InvalidMessage, SyncMessages.Invalid });
        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void Apply_WhenRefusedOnEmptyDirectory_ThenNoFileCreated()
    {
        var refused = SyncJson.Read<SyncPreferencesPayloadModel>(Encoding.UTF8.GetBytes(Json(Received()).Replace("\"fit\":\"contain\"", "\"fit\":\"COVER\"")));

        Assert.Throws<SyncException>(() => SyncPreferencesCodec.Apply(refused, _directory));

        Assert.Empty(Directory.GetFileSystemEntries(_directory));
    }

    [Fact]
    public void Apply_WhenSameAsLocal_ThenNothingWritten()
    {
        WriteLocal();
        var before = Snapshot();
        var times = WriteTimes();

        var result = SyncPreferencesCodec.Apply(SyncPreferencesCodec.Export(LocalAppearance(), LocalNotifications(), new GitSettingsModel(true)), _directory);

        Assert.False(result.Changed);
        Assert.Equal(before, Snapshot());
        Assert.Equal(times, WriteTimes());
    }

    [Fact]
    public void Apply_WhenReceived_ThenOtherFilesIdenticalByteForByte()
    {
        WriteLocal();
        foreach (var name in new[] { "shells.json", "editor.json", "updates.json", "shortcuts.json", "session.json" })
        {
            File.WriteAllText(Path.Combine(_directory, name), """{ "valeur": "locale" }""");
        }

        var before = Snapshot().Where(pair => pair.Key is not ("appearance.json" or "notifications.json" or "git.json")).ToList();

        SyncPreferencesCodec.Apply(Received(), _directory);

        Assert.Equal(before, Snapshot().Where(pair => pair.Key is not ("appearance.json" or "notifications.json" or "git.json")).ToList());
    }

    [Fact]
    public void Apply_WhenReceived_ThenAppliedMatchesExportOfWrittenFiles()
    {
        WriteLocal();

        var result = SyncPreferencesCodec.Apply(Received(), _directory);

        var exported = SyncPreferencesCodec.Export(new AppearanceSettingsRepository(_directory).Load(), new NotificationSettingsRepository(_directory).Load(), new GitSettingsRepository(_directory).Load());
        Assert.Equal(Json(exported), Json(result.Applied));
    }

    [Fact]
    public void Apply_WhenExportedFromAnotherPc_ThenRoundTripsThroughStrictJson()
    {
        var sender = Path.Combine(_directory, "emetteur");
        var payload = SyncJson.Read<SyncPreferencesPayloadModel>(SyncJson.Write(Received()));

        var result = SyncPreferencesCodec.Apply(payload, sender);

        Assert.Equal(Json(Received()), Json(result.Applied));
    }

    [Fact]
    public void Validate_WhenUnknownEnum_ThenRefused()
    {
        var received = Received() with { Appearance = Received().Appearance with { Ambiance = Received().Appearance.Ambiance with { Season = Received().Appearance.Ambiance.Season with { Snow = "tempete" } } } };

        var exception = Assert.Throws<SyncException>(() => SyncPreferencesCodec.Validate(received));

        Assert.Equal(SyncPreferencesCodec.InvalidMessage, exception.Message);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private static SyncPreferencesPayloadModel Received()
    {
        var ambiance = AmbianceSettingsModel.Default with
        {
            Enabled = true,
            Gradient = AmbianceSettingsModel.Default.Gradient with { Type = AmbianceGradientType.Radial },
            Background = AmbianceSettingsModel.Default.Background with { Fit = AmbianceFit.Contain }
        };
        var appearance = new AppearanceSettingsModel(18) { Accent = "#336699", Ambiance = ambiance };
        var notifications = NotificationSettingsModel.Default with { Sound = "Notification.Mail", DoneSound = "Notification.SMS" };
        return SyncPreferencesCodec.Export(appearance, notifications, new GitSettingsModel(false));
    }

    private static AppearanceSettingsModel LocalAppearance() => new AppearanceSettingsModel(12)
    {
        ProjectColors = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) { ["Tily"] = "#ff0000" },
        ProjectOutfits = new Dictionary<string, CompanionOutfitModel>(StringComparer.OrdinalIgnoreCase) { ["Tily"] = new(Hat: "viking") },
        Ambiance = AmbianceSettingsModel.Default with
        {
            Background = AmbianceSettingsModel.Default.Background with { Source = AmbianceSource.Media, MediaPath = "fond.png" }
        }
    }.Normalized();

    private static NotificationSettingsModel LocalNotifications() => NotificationSettingsModel.Default with { Sound = LocalWav, DoneSound = "Notification.SMS" };

    private void WriteLocal()
    {
        new AppearanceSettingsRepository(_directory).Save(LocalAppearance());
        new NotificationSettingsRepository(_directory).Save(LocalNotifications());
        new GitSettingsRepository(_directory).Save(new GitSettingsModel(true));
    }

    private Dictionary<string, string> Snapshot() =>
        Directory.GetFiles(_directory).ToDictionary(path => Path.GetFileName(path), path => Convert.ToBase64String(File.ReadAllBytes(path)));

    private Dictionary<string, DateTime> WriteTimes() =>
        Directory.GetFiles(_directory).ToDictionary(path => Path.GetFileName(path), File.GetLastWriteTimeUtc);

    private static string Json(SyncPreferencesPayloadModel payload) => Encoding.UTF8.GetString(SyncJson.Write(payload));
}
