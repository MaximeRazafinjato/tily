using System.Text.Json.Nodes;
using Tily.Core.ClaudeStream;
using Xunit;

namespace Tily.Core.Tests.ClaudeStream;

public sealed class ClaudeStreamTests
{
    private static List<ChatEventModel> Replay(string trace) =>
        File.ReadLines(Path.Combine(AppContext.BaseDirectory, "ClaudeStream", "Traces", trace + ".jsonl")).SelectMany(ClaudeStreamParser.Parse).ToList();

    [Fact]
    public void Parse_WhenTwoTurns_ThenTwoStartsTextsAndFinishesOnOneSession()
    {
        var events = Replay("multiturn");

        Assert.Equal(
            ("started|text|finished|started|text|finished", "un|deux", 1),
            (string.Join("|", events.Select(item => item.Kind.ToString().ToLowerInvariant())), string.Join("|", events.Where(item => item.Kind == ChatEventKind.Text).Select(item => item.Text)), events.Select(item => item.SessionId).OfType<string>().Distinct().Count()));
    }

    [Fact]
    public void Parse_WhenWriteNeedsApproval_ThenPermissionWithRequestToolAndPath()
    {
        var permission = Replay("permission").Single(item => item.Kind == ChatEventKind.Permission);

        Assert.Equal(("Write", @"C:\depot\sonde.txt", true), (permission.ToolName, permission.Summary, permission.RequestId?.Length > 0));
    }

    [Fact]
    public void Parse_WhenToolRuns_ThenToolAndItsResultShareTheId()
    {
        var events = Replay("permission");
        var tool = events.First(item => item.Kind == ChatEventKind.Tool);

        Assert.Equal(tool.ToolId, events.First(item => item.Kind == ChatEventKind.ToolResult).ToolId);
    }

    [Fact]
    public void Parse_WhenClaudeAsks_ThenQuestionWithOptionsAndNoToolLine()
    {
        var events = Replay("question");
        var question = events.Single(item => item.Kind == ChatEventKind.Question);

        Assert.Equal((2, false), (question.Input!["questions"]![0]!["options"]!.AsArray().Count, events.Any(item => item.Kind == ChatEventKind.Tool && item.ToolName == "AskUserQuestion")));
    }

    [Fact]
    public void Parse_WhenPlanMode_ThenPlanToApproveAndStreamedText()
    {
        var events = Replay("plan");

        Assert.Equal((true, true), (events.Single(item => item.Kind == ChatEventKind.Plan).Text!.Contains("plan.txt"), events.Any(item => item.Kind == ChatEventKind.TextDelta)));
    }

    [Fact]
    public void Parse_WhenInterrupted_ThenInterruptedAndFailedFinish()
    {
        var events = Replay("interrupt");

        Assert.Equal((true, true), (events.Any(item => item.Kind == ChatEventKind.Interrupted), events.Last(item => item.Kind == ChatEventKind.Finished).IsError));
    }

    [Fact]
    public void Parse_WhenLineIsNotJson_ThenNothing()
    {
        Assert.Empty(ClaudeStreamParser.Parse("pas du json"));
    }

    [Fact]
    public void Answer_WhenQuestionAnswered_ThenAllowWithAnswersKeyedByQuestion()
    {
        var questions = JsonNode.Parse("""{"questions":[{"question":"Couleur ?","options":[{"label":"Rouge"}]}]}""");

        var response = JsonNode.Parse(ClaudeStreamInput.Answer("r1", questions, new Dictionary<string, string> { ["Couleur ?"] = "Rouge" }))!;

        Assert.Equal(("control_response", "r1", "allow", "Rouge"), (response["type"]!.GetValue<string>(), response["response"]!["request_id"]!.GetValue<string>(), response["response"]!["response"]!["behavior"]!.GetValue<string>(), response["response"]!["response"]!["updatedInput"]!["answers"]!["Couleur ?"]!.GetValue<string>()));
    }

    [Fact]
    public void Arguments_WhenResuming_ThenStreamJsonStdioPermissionsResumeAndMcp()
    {
        var arguments = ClaudeStreamInput.Arguments("acceptEdits", "6347bf9e-6548-43e5-bb2b-b5687be24919", @"C:\données\claude-mcp.json");

        Assert.Equal("-p --input-format stream-json --output-format stream-json --verbose --include-partial-messages --permission-prompt-tool stdio --permission-mode acceptEdits --resume 6347bf9e-6548-43e5-bb2b-b5687be24919 --mcp-config C:\\données\\claude-mcp.json", string.Join(" ", arguments));
    }

    [Fact]
    public void Arguments_WhenReviewerProfile_ThenItsToolsOnlyBeforeTheMcpConfig()
    {
        var arguments = ClaudeStreamInput.Arguments(ClaudeChatProfiles.Mode, null, "mcp.json", ClaudeChatProfiles.AllowedTools(ClaudeChatProfiles.Reviewer));

        Assert.Equal("--permission-mode default --allowedTools Read Grep Glob Bash(git diff:*) Bash(git log:*) Bash(git show:*) mcp__tily__tily_review_suggest --mcp-config mcp.json", string.Join(" ", arguments.Skip(9)));
    }

    [Fact]
    public void AllowedTools_WhenProfileUnknown_ThenRefusedInFrench()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => ClaudeChatProfiles.AllowedTools("tout"));

        Assert.Equal("Profil de conversation inconnu : tout", exception.Message);
    }

    [Fact]
    public void Arguments_WhenModeOrSessionForged_ThenRefusedInFrench()
    {
        Assert.Throws<InvalidOperationException>(() => ClaudeStreamInput.Arguments("--dangerously-skip-permissions", null, null));
        var exception = Assert.Throws<InvalidOperationException>(() => ClaudeStreamInput.Arguments("default", "--resume", null));

        Assert.Equal("Identifiant de conversation Claude invalide.", exception.Message);
    }

    [Fact]
    public void UserMessage_WhenEmpty_ThenRefusedInFrench()
    {
        Assert.Throws<InvalidOperationException>(() => ClaudeStreamInput.UserMessage("  "));
    }
}
