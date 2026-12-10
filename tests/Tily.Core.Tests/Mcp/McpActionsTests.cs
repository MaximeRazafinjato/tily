using Tily.Core.Mcp;
using Xunit;

namespace Tily.Core.Tests.Mcp;

public sealed class McpActionsTests
{
    [Fact]
    public void Command_WhenSingleLine_ThenTrimmed()
    {
        var command = McpActions.Command("  pnpm dev  ");

        Assert.Equal("pnpm dev", command);
    }

    [Theory]
    [InlineData("pnpm install\npnpm dev")]
    [InlineData("pnpm install\rpnpm dev")]
    public void Command_WhenSeveralLines_ThenFailsInFrench(string command)
    {
        var error = Assert.Throws<InvalidOperationException>(() => McpActions.Command(command));

        Assert.Equal("La commande doit tenir sur une ligne : enchaînez plusieurs commandes avec « ; ».", error.Message);
    }

    [Fact]
    public void Command_WhenTooLong_ThenFails()
    {
        var error = Assert.Throws<InvalidOperationException>(() => McpActions.Command(new string('a', McpActions.MaxCommandChars + 1)));

        Assert.StartsWith("Commande trop longue", error.Message);
    }

    [Fact]
    public void Command_WhenBlank_ThenNothing()
    {
        var command = McpActions.Command(" ");

        Assert.Null(command);
    }

    [Fact]
    public void Name_WhenTooLong_ThenFails()
    {
        var error = Assert.Throws<InvalidOperationException>(() => McpActions.Name(new string('n', McpActions.MaxNameChars + 1)));

        Assert.StartsWith("Nom trop long", error.Message);
    }

    [Theory]
    [InlineData(McpActions.Run, true)]
    [InlineData(McpActions.Interrupt, true)]
    [InlineData(McpActions.Close, true)]
    [InlineData(McpBrowser.Open, true)]
    [InlineData(McpBrowser.Navigate, true)]
    [InlineData(McpBrowser.Reload, true)]
    [InlineData(McpBrowser.Resize, true)]
    [InlineData(McpBrowser.Console, true)]
    [InlineData(McpBrowser.Network, true)]
    [InlineData(McpBrowser.Screenshot, true)]
    [InlineData(McpBrowser.Snapshot, true)]
    [InlineData(McpBrowser.Click, true)]
    [InlineData(McpBrowser.Type, true)]
    [InlineData(McpBrowser.Press, true)]
    [InlineData(McpBrowser.Scroll, true)]
    [InlineData(McpBrowser.Evaluate, true)]
    [InlineData(McpActions.NewTab, false)]
    [InlineData(McpActions.Split, false)]
    [InlineData(McpWorktrees.Create, false)]
    [InlineData(McpLayout.Tool, false)]
    public void MayAskConsent_WhenTool_ThenWritingClosingAndBrowserTools(string tool, bool expected)
    {
        var mayAsk = McpActions.MayAskConsent(tool);

        Assert.Equal(expected, mayAsk);
    }

    [Fact]
    public void ConsentAnswerTimeout_WhenBrowserActionFollowsConsent_ThenExceedsWebConsentStartAndLongestActionDelays()
    {
        var webConsentDelay = TimeSpan.FromSeconds(120);
        var browserStartDelay = TimeSpan.FromSeconds(15);
        var longestBrowserActionDelay = TimeSpan.FromSeconds(45);

        var timeout = McpActions.ConsentAnswerTimeout;

        Assert.True(timeout > webConsentDelay + browserStartDelay + longestBrowserActionDelay);
    }

    [Theory]
    [InlineData("API\nprod")]
    [InlineData("API\u202Eprod")]
    [InlineData("API\u200Bprod")]
    [InlineData("API\u2028prod")]
    [InlineData("API\uFEFFprod")]
    [InlineData("API\u0085prod")]
    public void Name_WhenControlBidiOrInvisibleCharacter_ThenFailsInFrench(string name)
    {
        var error = Assert.Throws<InvalidOperationException>(() => McpActions.Name(name));

        Assert.StartsWith("Nom invalide", error.Message);
    }

    [Fact]
    public void Name_WhenLoneSurrogate_ThenFailsInFrench()
    {
        var name = "API" + (char)0xD800 + "prod";

        var error = Assert.Throws<InvalidOperationException>(() => McpActions.Name(name));

        Assert.StartsWith("Nom invalide", error.Message);
    }

    [Fact]
    public void Name_WhenAccentsAndEmoji_ThenKept()
    {
        var name = McpActions.Name("Café 🚀 › API");

        Assert.Equal("Café 🚀 › API", name);
    }

    [Fact]
    public void Name_WhenPadded_ThenTrimmed()
    {
        var name = McpActions.Name("  API  ");

        Assert.Equal("API", name);
    }
}
