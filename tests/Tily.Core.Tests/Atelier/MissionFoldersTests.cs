using Tily.Core.Atelier;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class MissionFoldersTests : IDisposable
{
    private static readonly DateTime Now = new(2026, 12, 1, 21, 30, 0, DateTimeKind.Local);
    private readonly string _root = Path.Combine(Path.GetTempPath(), "tily-atelier-" + Guid.NewGuid().ToString("N"), "Atelier é");

    [Fact]
    public void Create_WhenTitleGiven_ThenFolderHoldsBriefAgentsAndResults()
    {
        var mission = MissionFolders.Create(_root, "Offres d’emploi · monde", "Trouver les offres .NET.", MissionKind.Research, MissionAutonomy.All, Now);

        Assert.True(File.Exists(Path.Combine(mission.Folder, MissionFolders.Brief)) && Directory.Exists(Path.Combine(mission.Folder, MissionFolders.Agents)) && Directory.Exists(Path.Combine(mission.Folder, MissionFolders.Results)));
    }

    [Fact]
    public void Create_WhenTitleAccented_ThenSlugIsAscii()
    {
        var mission = MissionFolders.Create(_root, "Offres d’emploi · monde", "Objectif.", MissionKind.Research, MissionAutonomy.All, Now);

        Assert.Equal("offres-d-emploi-monde", mission.Name);
    }

    [Fact]
    public void Create_WhenFolderExists_ThenNameSuffixed()
    {
        MissionFolders.Create(_root, "Veille", "Objectif.", MissionKind.Research, MissionAutonomy.All, Now);

        var second = MissionFolders.Create(_root, "Veille", "Objectif.", MissionKind.Research, MissionAutonomy.All, Now);

        Assert.Equal("veille-2", second.Name);
    }

    [Fact]
    public void Create_WhenTitleEmpty_ThenRefusedInFrench()
    {
        var failure = Assert.Throws<MissionException>(() => MissionFolders.Create(_root, "  ", "Objectif.", MissionKind.Research, MissionAutonomy.All, Now));

        Assert.Equal("Donnez un titre à la mission.", failure.Message);
    }

    [Fact]
    public void Create_WhenAutonomyAll_ThenCommandBypassesPermissions()
    {
        var mission = MissionFolders.Create(_root, "Outil", "Objectif.", MissionKind.Tool, MissionAutonomy.All, Now);

        Assert.Equal("claude --permission-mode bypassPermissions", mission.Command);
    }

    [Fact]
    public void CreateAgent_WhenMissionExists_ThenAgentFolderBriefAndJournal()
    {
        var mission = MissionFolders.Create(_root, "Veille", "Objectif.", MissionKind.Research, MissionAutonomy.Edits, Now);

        var agent = MissionFolders.CreateAgent(mission.Folder, "Veille", "Amérique du Nord", "Chercher aux États-Unis.", MissionAutonomy.Edits, Now);

        Assert.Equal(("amerique-du-nord", true, true), (Path.GetFileName(agent.Folder), File.Exists(Path.Combine(agent.Folder, MissionFolders.AgentBrief)), File.ReadAllText(Path.Combine(mission.Folder, MissionFolders.Journal)).Contains("Agent lancé : Amérique du Nord")));
    }

    [Fact]
    public void CreateAgent_WhenCreated_ThenCommandFollowsAutonomyWithoutExtraFolder()
    {
        var mission = MissionFolders.Create(_root, "Veille", "Objectif.", MissionKind.Research, MissionAutonomy.Edits, Now);

        var agent = MissionFolders.CreateAgent(mission.Folder, "Veille", "Europe", "Consigne.", MissionAutonomy.Edits, Now);

        Assert.Equal("claude --permission-mode acceptEdits", agent.Command);
    }

    [Fact]
    public void Create_WhenMissionCreated_ThenChiefPromptCarriesObjectiveAndResultsFolder()
    {
        var mission = MissionFolders.Create(_root, "Veille", "Trouver les offres .NET.", MissionKind.Research, MissionAutonomy.All, Now);

        Assert.True(mission.Prompt.Contains("Trouver les offres .NET.") && mission.Prompt.Contains(Path.Combine(mission.Folder, MissionFolders.Results)) && mission.Prompt.Contains("tily_agent_start"));
    }

    [Theory]
    [InlineData(MissionKind.Research, "cite ses sources")]
    [InlineData(MissionKind.Tool, "README.md")]
    public void ChiefPrompt_WhenKindGiven_ThenAsksForItsDeliverable(MissionKind kind, string expected)
    {
        var prompt = MissionFolders.ChiefPrompt("Veille", "Objectif.", @"C:\Atelier\veille", kind);

        Assert.True(prompt.Contains("Livrable attendu") && prompt.Contains(expected));
    }

    [Fact]
    public void CreateAgent_WhenCreated_ThenPromptNamesAgentMissionAndBrief()
    {
        var mission = MissionFolders.Create(_root, "Veille", "Objectif.", MissionKind.Research, MissionAutonomy.All, Now);

        var agent = MissionFolders.CreateAgent(mission.Folder, "Veille", "Europe", "Chercher en Europe.", MissionAutonomy.All, Now);

        Assert.True(agent.Prompt.Contains("« Europe »") && agent.Prompt.Contains("« Veille »") && agent.Prompt.Contains("Chercher en Europe."));
    }

    [Fact]
    public void ResumeCommand_WhenSessionIsGuid_ThenResumesIt()
    {
        Assert.Equal("claude --permission-mode bypassPermissions --resume 0f8e3c1a-2b4d-4e6f-8a9b-1c2d3e4f5a6b", MissionFolders.ResumeCommand(MissionAutonomy.All, "0f8e3c1a-2b4d-4e6f-8a9b-1c2d3e4f5a6b"));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("abc; Remove-Item -Recurse C:\\")]
    [InlineData("0f8e3c1a-2b4d-4e6f-8a9b-1c2d3e4f5a6b; calc")]
    public void ResumeCommand_WhenSessionMissingOrNotGuid_ThenFreshCommand(string? session)
    {
        Assert.Equal("claude --permission-mode acceptEdits", MissionFolders.ResumeCommand(MissionAutonomy.Edits, session));
    }

    [Fact]
    public void CreateAgent_WhenMissionMissing_ThenRefused()
    {
        Assert.Throws<MissionException>(() => MissionFolders.CreateAgent(Path.Combine(_root, "absente"), null, "Europe", "Consigne.", MissionAutonomy.All, Now));
    }

    public void Dispose()
    {
        var parent = Path.GetDirectoryName(_root)!;
        if (Directory.Exists(parent))
        {
            Directory.Delete(parent, true);
        }
    }
}
