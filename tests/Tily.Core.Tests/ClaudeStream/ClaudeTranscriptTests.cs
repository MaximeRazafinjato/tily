using Tily.Core.ClaudeStream;
using Xunit;

namespace Tily.Core.Tests.ClaudeStream;

public sealed class ClaudeTranscriptTests
{
    private static readonly string Trace = Path.Combine(AppContext.BaseDirectory, "ClaudeStream", "Traces", "transcript.jsonl");

    [Fact]
    public void Read_WhenTranscript_ThenTypedMessagesToolsAndAnswersInOrder()
    {
        var events = ClaudeTranscript.Read(Trace);

        Assert.Equal(
            "userText:Crée un fichier sonde.|tool:sonde.txt|toolResult:|text:Fichier créé.|userText:Et maintenant ?|interrupted:",
            string.Join("|", events.Select(item => $"{item.Kind.ToString()[0].ToString().ToLowerInvariant()}{item.Kind.ToString()[1..]}:{(item.Kind == ChatEventKind.Tool ? item.Summary : item.Kind is ChatEventKind.ToolResult or ChatEventKind.Interrupted ? string.Empty : item.Text)}")));
    }

    [Fact]
    public void Events_WhenMetaSidechainOrRequestBlob_ThenNothing()
    {
        var lines = File.ReadAllLines(Trace);

        Assert.Equal((0, 0, 0), (ClaudeTranscript.Events(lines[1]).Count, ClaudeTranscript.Events(lines[3]).Count, ClaudeTranscript.Events(lines[7]).Count));
    }

    [Fact]
    public void Read_WhenLongerThanTheLimit_ThenKeepsTheLastEvents()
    {
        var file = Path.Combine(Path.GetTempPath(), $"transcript-{Guid.NewGuid():N}.jsonl");
        try
        {
            File.WriteAllLines(file, Enumerable.Range(0, ClaudeTranscript.MaxEvents + 20).Select(index => $$$"""{"type":"user","message":{"role":"user","content":"message {{{index}}}"}}"""));

            var events = ClaudeTranscript.Read(file);

            Assert.Equal((ClaudeTranscript.MaxEvents, "message 20", $"message {ClaudeTranscript.MaxEvents + 19}"), (events.Count, events[0].Text, events[^1].Text));
        }
        finally
        {
            File.Delete(file);
        }
    }
}
