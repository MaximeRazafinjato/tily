using System.Text.Json.Nodes;
using Tily.Core.Atelier;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class ClaudeFolderTrustTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-confiance-" + Guid.NewGuid().ToString("N"));
    private readonly string _config;
    private readonly string _home;

    public ClaudeFolderTrustTests()
    {
        Directory.CreateDirectory(_directory);
        _config = Path.Combine(_directory, ".claude.json");
        _home = Path.Combine(_directory, "maison");
    }

    private ClaudeFolderTrust Trust() => new(_config, _home);

    [Fact]
    public void Trust_WhenConfigHasOtherKeys_ThenAddsTrustAndKeepsTheRest()
    {
        File.WriteAllText(_config, """{ "numStartups": 3, "projects": { "C:/autre": { "allowedTools": [] } }, "mcpServers": {} }""");
        var atelier = Path.Combine(_home, "Documents", "Atelier");

        Trust().Trust(atelier);

        var root = JsonNode.Parse(File.ReadAllText(_config))!;
        Assert.Equal((3, true, true, true), (root["numStartups"]!.GetValue<int>(), root["projects"]!["C:/autre"] is not null, root["mcpServers"] is not null, root["projects"]![atelier.Replace('\\', '/')]!["hasTrustDialogAccepted"]!.GetValue<bool>()));
    }

    [Fact]
    public void IsTrusted_WhenParentTrusted_ThenSubfolderCovered()
    {
        var atelier = Path.Combine(_home, "Documents", "Atelier");
        Trust().Trust(atelier);

        Assert.Equal((true, true, false), (Trust().IsTrusted(Path.Combine(atelier, "veille-emploi")), Trust().IsTrusted(atelier), Trust().IsTrusted(Path.Combine(_home, "Documents"))));
    }

    [Fact]
    public void IsTrusted_WhenOnlyHomeMarked_ThenNotCovered()
    {
        File.WriteAllText(_config, $$"""{ "projects": { "{{_home.Replace('\\', '/')}}": { "hasTrustDialogAccepted": true } } }""");

        Assert.False(Trust().IsTrusted(Path.Combine(_home, "Documents", "Atelier")));
    }

    [Fact]
    public void Trust_WhenHome_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<MissionException>(() => Trust().Trust(_home));

        Assert.Contains("n’approuve pas", exception.Message);
    }

    [Fact]
    public void Trust_WhenEntryExistsWithBackslashes_ThenUpdatesItInPlace()
    {
        var atelier = Path.Combine(_home, "Atelier");
        File.WriteAllText(_config, $$"""{ "projects": { {{System.Text.Json.JsonSerializer.Serialize(atelier)}}: { "hasTrustDialogAccepted": false, "history": [] } } }""");

        Trust().Trust(atelier);

        var projects = JsonNode.Parse(File.ReadAllText(_config))!["projects"]!.AsObject();
        Assert.Equal((1, true, true), (projects.Count, projects[atelier]!["hasTrustDialogAccepted"]!.GetValue<bool>(), projects[atelier]!["history"] is not null));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
