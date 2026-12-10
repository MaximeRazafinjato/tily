using System.Text.Json;
using Tily.Core.Browser;
using Xunit;

namespace Tily.Core.Tests.Browser;

public sealed class BrowserPageScriptTests
{
    private const string Secret = "0123456789ABCDEF";

    [Fact]
    public void Keys_WhenChordRepeated_ThenListedOnce()
    {
        var script = BrowserPageScript.Keys(["Ctrl+Alt+F9", "Ctrl+Alt+F9"], Secret);

        Assert.Single(script.Split("F9").Skip(1));
    }

    [Fact]
    public void Keys_WhenChordContainsScriptTag_ThenEscaped()
    {
        var script = BrowserPageScript.Keys(["</script>"], Secret);

        Assert.DoesNotContain("</script>", script);
    }

    [Fact]
    public void Keys_WhenNoChords_ThenEmptyListAndKeyMessageType()
    {
        var script = BrowserPageScript.Keys([], Secret);

        Assert.Equal((true, true), (script.Contains("new Set([])"), script.Contains($"\"type\":\"{BrowserPageScript.KeyMessage}\"")));
    }

    [Fact]
    public void Keys_WhenTilyDrivesThePage_ThenChordsLeftToThePage()
    {
        var script = BrowserPageScript.Keys(["Ctrl+P"], Secret);

        Assert.Contains($"window.{BrowserPageDriver.DrivingFlag} ||", script);
    }

    [Fact]
    public void Keys_WhenEventSynthesizedByThePage_ThenIgnored()
    {
        var script = BrowserPageScript.Keys(["Ctrl+P"], Secret);

        Assert.Contains("!event.isTrusted ||", script);
    }

    [Fact]
    public void Keys_WhenBuilt_ThenSecretKeptInClosureOnly()
    {
        var script = BrowserPageScript.Keys(["Ctrl+P"], Secret);

        Assert.Equal((1, false), (script.Split(Secret).Length - 1, script.Contains("window.__tilySecret")));
    }

    [Fact]
    public void Chords_WhenReplayed_ThenCarriesNoSecretNorListener()
    {
        var script = BrowserPageScript.Chords(["Ctrl+P"]);

        Assert.Equal((false, true), (script.Contains("addEventListener"), script.Contains(JsonSerializer.Serialize(new[] { "Ctrl+P" }))));
    }

    [Fact]
    public void ReadKey_WhenSecretMatches_ThenKeyRead()
    {
        var message = $"{{\"type\":\"tily.key\",\"secret\":\"{Secret}\",\"key\":\"p\",\"code\":\"KeyP\",\"ctrlKey\":true,\"shiftKey\":false,\"altKey\":false}}";

        var key = BrowserPageScript.ReadKey(message, Secret);

        Assert.Equal(new BrowserPageKeyModel("p", "KeyP", true, false, false), key);
    }

    [Theory]
    [InlineData("{\"type\":\"tily.key\",\"key\":\"p\",\"code\":\"KeyP\",\"ctrlKey\":true}")]
    [InlineData("{\"type\":\"tily.key\",\"secret\":\"forge\",\"key\":\"p\",\"code\":\"KeyP\",\"ctrlKey\":true}")]
    [InlineData("{\"type\":\"autre\",\"secret\":\"0123456789ABCDEF\",\"key\":\"p\",\"code\":\"KeyP\"}")]
    [InlineData("{\"type\":\"tily.key\",\"secret\":\"0123456789ABCDEF\",\"code\":\"KeyP\"}")]
    [InlineData("pas du json")]
    [InlineData(null)]
    public void ReadKey_WhenForgedOrIncomplete_ThenIgnored(string? message)
    {
        var key = BrowserPageScript.ReadKey(message, Secret);

        Assert.Null(key);
    }
}
