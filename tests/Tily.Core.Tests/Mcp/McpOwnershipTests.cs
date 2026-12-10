using System.Text.Json;
using Tily.Core.Mcp;
using Xunit;

namespace Tily.Core.Tests.Mcp;

public sealed class McpOwnershipTests
{
    private const string Caller = "claude-pane";

    private static JsonElement Result(string json) => JsonDocument.Parse(json).RootElement.Clone();

    private static string Describe(McpOwnedModel owned) => $"panes: {string.Join(", ", owned.Panes)} ; onglets: {string.Join(", ", owned.Tabs)}";

    [Fact]
    public void Of_WhenNothingRecorded_ThenEmpty()
    {
        var ownership = new McpOwnership();

        var owned = ownership.Of(Caller);

        Assert.Equal(McpOwnedModel.Empty, owned);
    }

    [Theory]
    [InlineData(McpActions.OpenWorkspace)]
    [InlineData(McpActions.NewTab)]
    public void Record_WhenWorkspaceOrTabOpened_ThenTabAndPaneOwned(string tool)
    {
        var ownership = new McpOwnership();

        ownership.Record(tool, Caller, Result("""{"workspace":{"id":"w1","name":"API"},"tab":{"id":"t1","name":"api"},"pane":{"id":"p1","path":"C:\\api","shell":"powershell"}}"""));

        var owned = ownership.Of(Caller);
        Assert.Equal("panes: p1 ; onglets: t1", Describe(owned));
    }

    [Fact]
    public void Record_WhenSplit_ThenOnlyNewPaneOwned()
    {
        var ownership = new McpOwnership();

        ownership.Record(McpActions.Split, Caller, Result("""{"workspace":{"id":"w1","name":"API"},"tab":{"id":"t1","name":"api"},"pane":{"id":"p2","path":"C:\\api","shell":"powershell"}}"""));

        var owned = ownership.Of(Caller);
        Assert.Equal("panes: p2 ; onglets: ", Describe(owned));
    }

    [Fact]
    public void Record_WhenBrowserOpenedInTab_ThenTabAndPaneOwned()
    {
        var ownership = new McpOwnership();

        ownership.Record(McpBrowser.Open, Caller, Result("""{"pane":"b1","tab":"t2","location":"API › Navigateur","placement":"tab"}"""));

        var owned = ownership.Of(Caller);
        Assert.Equal("panes: b1 ; onglets: t2", Describe(owned));
    }

    [Fact]
    public void Record_WhenBrowserOpenedBeside_ThenTabNotOwned()
    {
        var ownership = new McpOwnership();

        ownership.Record(McpBrowser.Open, Caller, Result("""{"pane":"b1","tab":"t1","location":"API › api","placement":"right"}"""));

        var owned = ownership.Of(Caller);
        Assert.Equal("panes: b1 ; onglets: ", Describe(owned));
    }

    [Fact]
    public void Record_WhenWorktreeCreated_ThenTabPaneAndInstallPaneOwned()
    {
        var ownership = new McpOwnership();

        ownership.Record(McpWorktrees.Create, Caller, Result("""{"workspace":{"id":"w2","name":"x"},"tab":{"id":"t3","name":"x"},"pane":"p3","installPane":"p4"}"""));

        var owned = ownership.Of(Caller);
        Assert.Equal("panes: p3, p4 ; onglets: t3", Describe(owned));
    }

    [Theory]
    [InlineData(McpActions.Run)]
    [InlineData(McpActions.Focus)]
    [InlineData(McpLayout.Tool)]
    public void Record_WhenToolCreatesNothing_ThenNothingOwned(string tool)
    {
        var ownership = new McpOwnership();

        ownership.Record(tool, Caller, Result("""{"tab":{"id":"t1","name":"api"},"pane":{"id":"p1"}}"""));

        Assert.Equal(McpOwnedModel.Empty, ownership.Of(Caller));
    }

    [Fact]
    public void Of_WhenAnotherCaller_ThenNothingOwned()
    {
        var ownership = new McpOwnership();
        ownership.Record(McpActions.Split, Caller, Result("""{"pane":{"id":"p2"}}"""));

        var owned = ownership.Of("other-pane");

        Assert.Equal(McpOwnedModel.Empty, owned);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("..\\pane")]
    public void Record_WhenCallerInvalid_ThenNothingOwned(string? caller)
    {
        var ownership = new McpOwnership();

        ownership.Record(McpActions.Split, caller, Result("""{"pane":{"id":"p2"}}"""));

        Assert.Equal(McpOwnedModel.Empty, ownership.Of(caller));
    }

    [Theory]
    [InlineData("""{"pane":{"id":"..\\p2"}}""")]
    [InlineData("""{"pane":{"id":42}}""")]
    [InlineData("""{"pane":"p2"}""")]
    [InlineData("""["p2"]""")]
    public void Record_WhenResultMalformed_ThenNothingOwned(string json)
    {
        var ownership = new McpOwnership();

        ownership.Record(McpActions.Split, Caller, Result(json));

        Assert.Equal(McpOwnedModel.Empty, ownership.Of(Caller));
    }

    [Fact]
    public void Record_WhenNoResult_ThenNothingOwned()
    {
        var ownership = new McpOwnership();

        ownership.Record(McpActions.Split, Caller, null);

        Assert.Equal(McpOwnedModel.Empty, ownership.Of(Caller));
    }

    [Fact]
    public void Record_WhenSamePaneTwice_ThenListedOnce()
    {
        var ownership = new McpOwnership();
        ownership.Record(McpActions.Split, Caller, Result("""{"pane":{"id":"p2"}}"""));

        ownership.Record(McpActions.Split, Caller, Result("""{"pane":{"id":"p2"}}"""));

        Assert.Equal(["p2"], ownership.Of(Caller).Panes);
    }

    [Fact]
    public void Record_WhenBeyondLimit_ThenOldestForgotten()
    {
        var ownership = new McpOwnership();

        for (var index = 0; index <= McpOwnership.MaxEntriesPerCaller; index++)
        {
            ownership.Record(McpActions.Split, Caller, Result($$$"""{"pane":{"id":"p{{{index}}}"}}"""));
        }

        var panes = ownership.Of(Caller).Panes;
        Assert.Equal((McpOwnership.MaxEntriesPerCaller, "p1"), (panes.Count, panes[0]));
    }
}
