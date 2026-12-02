using System.Text.Json;
using Tily.Core.Atelier;
using Xunit;

namespace Tily.Core.Tests.Atelier;

public sealed class TaskPlanTests : IDisposable
{
    private const string Pane = "0123456789abcdef0123456789abcdef";

    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-plan-" + Guid.NewGuid().ToString("N"));

    private static string ToolUse(string id, string plan) =>
        JsonSerializer.Serialize(new { type = "assistant", message = new { content = new object[] { new { type = "tool_use", id, name = "ExitPlanMode", input = new { plan } } } } });

    private static string ToolResult(string id, bool error) =>
        JsonSerializer.Serialize(new { type = "user", message = new { content = new object[] { new { type = "tool_result", tool_use_id = id, is_error = error, content = "x" } } } });

    private string Transcript(params string[] lines)
    {
        Directory.CreateDirectory(_data);
        var path = Path.Combine(_data, "session.jsonl");
        File.WriteAllLines(path, lines);
        return path;
    }

    [Fact]
    public void StepsOf_WhenNumberedList_ThenTopLevelItemsWithoutEmphasis()
    {
        var steps = TaskPlan.StepsOf("# Plan\n\n1. **Ajouter** la pagination serveur\n   - détail ignoré\n2. Mettre à jour `DossierList`\n3) Écrire les tests\n");

        Assert.Equal(["Ajouter la pagination serveur", "Mettre à jour DossierList", "Écrire les tests"], steps);
    }

    [Fact]
    public void StepsOf_WhenOnlyBullets_ThenBulletItems()
    {
        Assert.Equal(["Lire le code", "Corriger"], TaskPlan.StepsOf("Plan :\n- Lire le code\n  - sous-point\n* Corriger\n"));
    }

    [Fact]
    public void ApprovedSteps_WhenFirstPlanRejectedAndSecondApproved_ThenSecondPlan()
    {
        var transcript = Transcript(ToolUse("a", "1. Premier jet"), ToolResult("a", true), ToolUse("b", "1. Version validée\n2. Tests"), ToolResult("b", false));

        Assert.Equal(["Version validée", "Tests"], TaskPlan.ApprovedSteps(transcript));
    }

    [Fact]
    public void ApprovedSteps_WhenPlanNotYetAnswered_ThenNoSteps()
    {
        Assert.Null(TaskPlan.ApprovedSteps(Transcript(ToolUse("a", "1. En attente"))));
    }

    [Fact]
    public void TranscriptOf_WhenPaneIdNotAnIdentifier_ThenNull()
    {
        Assert.Null(TaskPlan.TranscriptOf(_data, @"..\..\secret"));
    }

    [Fact]
    public void TranscriptOf_WhenStateFileNamesExistingTranscript_ThenItsPath()
    {
        var transcript = Transcript(ToolUse("a", "1. x"));
        Directory.CreateDirectory(Path.Combine(_data, "agents"));
        File.WriteAllText(Path.Combine(_data, "agents", $"{Pane}.json"), JsonSerializer.Serialize(new { agent = "claude", state = "working", transcript }));

        Assert.Equal(transcript, TaskPlan.TranscriptOf(_data, Pane));
    }

    public void Dispose()
    {
        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, true);
        }
    }
}
