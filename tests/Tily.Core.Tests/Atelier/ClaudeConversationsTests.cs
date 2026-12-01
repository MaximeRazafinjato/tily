using Tily.Core.Atelier;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class ClaudeConversationsTests : IDisposable
{
    private const string Saved = "0f8e3c1a-2b4d-4e6f-8a9b-1c2d3e4f5a6b";
    private readonly string _projects = Path.Combine(Path.GetTempPath(), "tily-conversations-" + Guid.NewGuid().ToString("N"));

    public ClaudeConversationsTests()
    {
        var project = Path.Combine(_projects, "C--Users-moi-Documents-Atelier-veille");
        Directory.CreateDirectory(project);
        File.WriteAllText(Path.Combine(project, $"{Saved}.jsonl"), "{}\n");
    }

    [Theory]
    [InlineData(Saved, true)]
    [InlineData("1a2b3c4d-0000-4e6f-8a9b-1c2d3e4f5a6b", false)]
    [InlineData("..\\..\\secret", false)]
    [InlineData(null, false)]
    public void Exists_WhenSessionGiven_ThenTrueOnlyForASavedConversation(string? session, bool expected)
    {
        Assert.Equal(expected, new ClaudeConversations(_projects).Exists(session));
    }

    [Fact]
    public void RestartPrompt_WhenConversationLost_ThenCarriesObjectiveAndSaysMissionStarted()
    {
        var prompt = MissionFolders.RestartPrompt("Veille", "Trouver les offres .NET.", @"C:\Atelier\veille", MissionKind.Research);

        Assert.True(prompt.Contains("Trouver les offres .NET.") && prompt.Contains("déjà commencé") && prompt.Contains("tily_agent_start"));
    }

    [Fact]
    public void ResumeCommand_WhenGuid_ThenResumesIt()
    {
        Assert.Equal($"claude --resume {Saved}", ClaudeConversations.ResumeCommand(Saved));
    }

    [Fact]
    public void ResumeCommand_WhenNotGuid_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<MissionException>(() => ClaudeConversations.ResumeCommand("x; calc"));

        Assert.Contains("invalide", exception.Message);
    }

    public void Dispose()
    {
        if (Directory.Exists(_projects))
        {
            Directory.Delete(_projects, true);
        }
    }
}
