using System.Text.Json.Nodes;
using Tily.Core.Atelier;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class ClaudeBypassPromptTests : IDisposable
{
    private readonly string _folder = Path.Combine(Path.GetTempPath(), "tily-bypass-" + Guid.NewGuid().ToString("N"), "réglages");

    private string SettingsFile => Path.Combine(_folder, "settings.json");

    [Fact]
    public void Skip_WhenSettingsHaveHooks_ThenAddsTheKeyAndKeepsTheRest()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(SettingsFile, "{ // commentaire\n \"hooks\": { \"Stop\": [] }, \"model\": \"opus\" }");

        new ClaudeBypassPrompt(SettingsFile).Skip();

        var root = JsonNode.Parse(File.ReadAllText(SettingsFile))!.AsObject();
        Assert.Equal((true, "opus", true), (root["skipDangerousModePermissionPrompt"]!.GetValue<bool>(), root["model"]!.GetValue<string>(), root.ContainsKey("hooks")));
    }

    [Fact]
    public void IsSkipped_WhenFileMissingThenSkipped_ThenFalseThenTrue()
    {
        var prompt = new ClaudeBypassPrompt(SettingsFile);
        var before = prompt.IsSkipped();

        prompt.Skip();

        Assert.Equal((false, true), (before, prompt.IsSkipped()));
    }

    [Fact]
    public void Skip_WhenSettingsUnreadable_ThenRefusedInFrenchAndFileKept()
    {
        Directory.CreateDirectory(_folder);
        File.WriteAllText(SettingsFile, "{ pas du json");

        var exception = Assert.Throws<MissionException>(() => new ClaudeBypassPrompt(SettingsFile).Skip());

        Assert.Equal((true, "{ pas du json"), (exception.Message.Contains("ne le modifie pas"), File.ReadAllText(SettingsFile)));
    }

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_folder)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }
}
