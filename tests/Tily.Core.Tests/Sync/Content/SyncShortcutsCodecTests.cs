using System.Text.Json;
using Tily.Core.Shortcuts;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncShortcutsCodecTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    public SyncShortcutsCodecTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void Apply_WhenOverride_ThenOnlyDifferencesWritten()
    {
        SyncShortcutsCodec.Apply(Payload(bindings: new() { ["palette"] = ("Ctrl+Shift+P", null) }), _directory);

        using var written = JsonDocument.Parse(File.ReadAllText(Path.Combine(_directory, ShortcutSettingsRepository.FileName)));
        Assert.Equal(["palette"], written.RootElement.GetProperty("bindings").EnumerateObject().Select(property => property.Name));
    }

    [Fact]
    public void Apply_WhenOverride_ThenLoadedSettingsUseIt()
    {
        SyncShortcutsCodec.Apply(Payload(leader: "Ctrl+Alt+Space", timeout: 8, bindings: new() { ["palette"] = ("Ctrl+Shift+P", "") }), _directory);

        var loaded = new ShortcutSettingsRepository(_directory).Load();
        Assert.Equal(("Ctrl+Alt+Space", 8, "Ctrl+Shift+P", ""), (loaded.Leader, loaded.LeaderTimeoutSeconds, loaded.Bindings!["palette"].Direct, loaded.Bindings["palette"].Leader));
    }

    [Theory]
    [InlineData("palette.open", "Ctrl+K", null)]
    [InlineData("Palette", "Ctrl+K", null)]
    [InlineData("palette", "ctrl+k", null)]
    [InlineData("palette", "Ctrl+Nope", null)]
    [InlineData("palette", " ", null)]
    [InlineData("palette", "Ctrl + K", null)]
    [InlineData("palette", "Ctrl+\u202E", null)]
    [InlineData("palette", "Ctrl+\u200B", null)]
    [InlineData("palette", "Ctrl+\uD800", null)]
    [InlineData("palette", "Ctrl+\uFE0F", null)]
    [InlineData("palette", "Ctrl+\u034F", null)]
    [InlineData("palette", "Ctrl+\u3164", null)]
    [InlineData("palette", "Ctrl+\u2800", null)]
    [InlineData("palette", null, "\u3164")]
    [InlineData("palette", null, "p")]
    [InlineData("palette", null, "Ctrl+P")]
    public void Apply_WhenBindingNotCanonical_ThenRefusedWithFixedMessage(string command, string? direct, string? leader)
    {
        var exception = Assert.Throws<SyncException>(() => SyncShortcutsCodec.Apply(Payload(bindings: new() { [command] = (direct, leader) }), _directory));

        Assert.Equal(SyncShortcutsCodec.InvalidMessage, exception.Message);
    }

    [Theory]
    [InlineData("")]
    [InlineData("ctrl+space")]
    [InlineData("Ctrl+\u202E")]
    [InlineData("Ctrl+\uFE0F")]
    [InlineData("Ctrl+\u3164")]
    public void Apply_WhenLeaderNotCanonical_ThenRefusedWithFixedMessage(string leader)
    {
        var exception = Assert.Throws<SyncException>(() => SyncShortcutsCodec.Apply(Payload(leader: leader), _directory));

        Assert.Equal(SyncShortcutsCodec.InvalidMessage, exception.Message);
    }

    [Theory]
    [InlineData("Ctrl+C", 5, "Ctrl+Shift+P", "Ctrl+Shift+Y")]
    [InlineData("Ctrl+Space", 0, "Ctrl+Shift+P", "Ctrl+Shift+Y")]
    [InlineData("Ctrl+Space", 61, "Ctrl+Shift+P", "Ctrl+Shift+Y")]
    [InlineData("Ctrl+Space", 5, "Ctrl+C", "Ctrl+Shift+Y")]
    [InlineData("Ctrl+Space", 5, "Ctrl+Space", "Ctrl+Shift+Y")]
    [InlineData("Ctrl+Space", 5, "K", "Ctrl+Shift+Y")]
    [InlineData("Ctrl+Space", 5, "Ctrl+Shift+Y", "Ctrl+Shift+Y")]
    public void Apply_WhenRuleBroken_ThenRefusedWithRuleMessage(string leader, int timeout, string paletteDirect, string newTabDirect)
    {
        var payload = Payload(leader: leader, timeout: timeout, bindings: new() { ["palette"] = (paletteDirect, null), ["newTab"] = (newTabDirect, null) });

        var exception = Assert.Throws<SyncException>(() => SyncShortcutsCodec.Apply(payload, _directory));

        Assert.StartsWith(SyncShortcutsCodec.RefusedPrefix, exception.Message);
    }

    [Fact]
    public void Apply_WhenLeaderKeyReserved_ThenRefusedWithRuleMessage()
    {
        var exception = Assert.Throws<SyncException>(() => SyncShortcutsCodec.Apply(Payload(bindings: new() { ["palette"] = (null, "Escape") }), _directory));

        Assert.Equal(SyncShortcutsCodec.RefusedPrefix + "Échap après le Leader est réservé : il annule le Leader.", exception.Message);
    }

    [Fact]
    public void Apply_WhenRefused_ThenLocalFileUntouched()
    {
        var repository = new ShortcutSettingsRepository(_directory);
        repository.Save(SyncShortcutsCodec.Validate(Payload(bindings: new() { ["palette"] = ("Ctrl+Shift+P", null) })));
        var before = File.ReadAllBytes(repository.FilePath);

        Assert.Throws<SyncException>(() => SyncShortcutsCodec.Apply(Payload(bindings: new() { ["palette"] = ("Ctrl+C", null) }), _directory));

        Assert.Equal(before, File.ReadAllBytes(repository.FilePath));
    }

    [Fact]
    public void Apply_WhenRefusedOnEmptyDirectory_ThenNoFileCreated()
    {
        Assert.Throws<SyncException>(() => SyncShortcutsCodec.Apply(Payload(bindings: new() { ["palette"] = ("Ctrl+C", null) }), _directory));

        Assert.Empty(Directory.GetFileSystemEntries(_directory));
    }

    [Fact]
    public void Apply_WhenSameAsLocal_ThenNotWritten()
    {
        var repository = new ShortcutSettingsRepository(_directory);
        repository.Save(SyncShortcutsCodec.Validate(Payload(bindings: new() { ["palette"] = ("Ctrl+Shift+P", null) })));
        var writtenAt = File.GetLastWriteTimeUtc(repository.FilePath);

        var result = SyncShortcutsCodec.Apply(SyncShortcutsCodec.Export(repository.Load()), _directory);

        Assert.Equal((false, writtenAt), (result.Changed, File.GetLastWriteTimeUtc(repository.FilePath)));
    }

    [Fact]
    public void Export_WhenDefaults_ThenNoBindings()
    {
        var payload = SyncShortcutsCodec.Export(ShortcutSettingsModel.Default);

        Assert.Equal((ShortcutCatalog.DefaultLeader, ShortcutCatalog.DefaultLeaderTimeoutSeconds, 0), (payload.Leader, payload.LeaderTimeoutSeconds, payload.Bindings!.Count));
    }

    [Fact]
    public void Export_WhenOverrides_ThenOnlyDifferencesExported()
    {
        var settings = SyncShortcutsCodec.Validate(Payload(bindings: new() { ["palette"] = ("Ctrl+Shift+P", null), ["newTab"] = ("Ctrl+Shift+T", null) }));

        var payload = SyncShortcutsCodec.Export(settings);

        Assert.Equal(["palette"], payload.Bindings!.Keys);
    }

    [Fact]
    public void Apply_WhenExportedFromAnotherPc_ThenRoundTripsThroughStrictJson()
    {
        var exported = SyncShortcutsCodec.Export(SyncShortcutsCodec.Validate(Payload(leader: "Ctrl+Alt+Space", bindings: new() { ["palette"] = ("Ctrl+Shift+P", ""), ["toggleGit"] = ("", "Y") })));

        var result = SyncShortcutsCodec.Apply(SyncJson.Read<SyncShortcutsPayloadModel>(SyncJson.Write(exported)), _directory);

        Assert.Equal(SyncJson.Write(exported), SyncJson.Write(SyncShortcutsCodec.Export(new ShortcutSettingsRepository(_directory).Load())));
        Assert.True(result.Changed);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }

    private static SyncShortcutsPayloadModel Payload(string? leader = ShortcutCatalog.DefaultLeader, int? timeout = ShortcutCatalog.DefaultLeaderTimeoutSeconds, Dictionary<string, (string? Direct, string? Leader)>? bindings = null) => new()
    {
        Format = SyncJson.CurrentFormat,
        Leader = leader,
        LeaderTimeoutSeconds = timeout,
        Bindings = (bindings ?? []).ToDictionary(pair => pair.Key, pair => new SyncShortcutBindingModel { Direct = pair.Value.Direct, Leader = pair.Value.Leader })
    };
}
