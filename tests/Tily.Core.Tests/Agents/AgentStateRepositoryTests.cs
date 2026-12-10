using Tily.Core.Agents;
using Xunit;

namespace Tily.Core.Tests.Agents;

public sealed class AgentStateRepositoryTests : IDisposable
{
    private const string EscapingPaneId = "..\\victime";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));
    private readonly AgentStateRepository _states;
    private readonly string _victim;

    public AgentStateRepositoryTests()
    {
        _states = new AgentStateRepository(_directory);
        Directory.CreateDirectory(_states.Directory);
        _victim = Path.Combine(_directory, "victime.json");
        File.WriteAllText(_victim, "{ \"agent\": \"claude\", \"state\": \"waiting\" }");
    }

    [Fact]
    public void Delete_WhenPaneIdEscapesFolder_ThenOutsideFileKept()
    {
        _states.Delete(EscapingPaneId);

        Assert.True(File.Exists(_victim), "Un fichier hors du dossier des agents ne doit jamais être supprimé.");
    }

    [Fact]
    public void Read_WhenPaneIdEscapesFolder_ThenNoState()
    {
        var state = _states.Read(EscapingPaneId, DateTime.MinValue);

        Assert.Null(state);
    }

    [Fact]
    public void FilePathFor_WhenPaneIdEscapesFolder_ThenThrows()
    {
        Assert.Throws<InvalidOperationException>(() => _states.FilePathFor(EscapingPaneId));
    }

    [Fact]
    public void SubagentFilePathFor_WhenAgentIdHasHundredCharacters_ThenStaysInAgentsFolder()
    {
        var agentId = new string('b', 100);

        var path = _states.SubagentFilePathFor("pane", agentId);

        Assert.Equal(Path.Combine(_states.Directory, $"pane.sub.{agentId}.json"), path);
    }

    [Fact]
    public void SubagentFilePathFor_WhenAgentIdEscapesFolder_ThenThrows()
    {
        Assert.Throws<InvalidOperationException>(() => _states.SubagentFilePathFor("pane", EscapingPaneId));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
