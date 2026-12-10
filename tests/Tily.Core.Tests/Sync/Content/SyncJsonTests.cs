using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Registry;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncJsonTests
{
    private const string Binding = """{"direct":"Ctrl+K","leader":null}""";
    private const string Shortcuts = """{"format":1,"leader":"Ctrl+Space","leaderTimeoutSeconds":5,"bindings":{"palette.open":""" + Binding + "}}";

    [Fact]
    public void Read_WhenStrictPayload_ThenDeserialized()
    {
        var payload = SyncJson.Read<SyncShortcutsPayloadModel>(Utf8(Shortcuts));

        Assert.Equal("Ctrl+K", payload.Bindings!["palette.open"].Direct);
    }

    [Fact]
    public void Write_WhenRead_ThenRoundTripsInCamelCase()
    {
        var payload = SyncJson.Read<SyncShortcutsPayloadModel>(Utf8(Shortcuts));

        var written = SyncJson.Write(payload);

        Assert.Contains("\"leaderTimeoutSeconds\":5", Encoding.UTF8.GetString(written));
        Assert.Equal(payload.Leader, SyncJson.Read<SyncShortcutsPayloadModel>(written).Leader);
    }

    [Theory]
    [InlineData("""{"format":1,"format":1,"leader":null,"leaderTimeoutSeconds":null,"bindings":null}""")]
    [InlineData("""{"format":1,"leader":null,"leaderTimeoutSeconds":null,"bindings":{"a":""" + Binding + ""","a":""" + Binding + "}}")]
    [InlineData("""{"format":1,"leader":null,"leaderTimeoutSeconds":null,"bindings":{"a":{"direct":null,"direct":null,"leader":null}}}""")]
    [InlineData("""{"format":1,"leader":null,"leaderTimeoutSeconds":null,"bindings":null,"shells":[]}""")]
    [InlineData("""{"Format":1,"leader":null,"leaderTimeoutSeconds":null,"bindings":null}""")]
    [InlineData("""{"format":1,"Leader":null,"leaderTimeoutSeconds":null,"bindings":null}""")]
    [InlineData("""{"format":1,"leader":null,"leaderTimeoutSeconds":null}""")]
    [InlineData("""{"format":"1","leader":null,"leaderTimeoutSeconds":null,"bindings":null}""")]
    [InlineData("""{"format":1,"leader":null,"leaderTimeoutSeconds":"5","bindings":null}""")]
    [InlineData("""{"format":1.5,"leader":null,"leaderTimeoutSeconds":null,"bindings":null}""")]
    [InlineData("""{"format":1,"leader":1,"leaderTimeoutSeconds":null,"bindings":null}""")]
    [InlineData("""{"format":1,"leader":null,"leaderTimeoutSeconds":null,"bindings":null} {}""")]
    [InlineData("""{"format":1,"leader":null,"leaderTimeoutSeconds":null,"bindings":null,}""")]
    [InlineData("null")]
    [InlineData("")]
    public void Read_WhenNotStrictlyValid_ThenRefusedAsInvalid(string json)
    {
        var exception = Assert.Throws<SyncException>(() => SyncJson.Read<SyncShortcutsPayloadModel>(Utf8(json)));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Theory]
    [InlineData("""{"format":1,"sessionVersion":1,"panes":null}""")]
    [InlineData("""{"format":1,"sessionVersion":null,"panes":{}}""")]
    [InlineData("""{"format":1,"sessionVersion":1.5,"panes":{}}""")]
    [InlineData("""{"format":1,"sessionVersion":1,"panes":{"p":1}}""")]
    public void Read_WhenNullOrWrongTypeOnNonNullable_ThenRefused(string json)
    {
        var exception = Assert.Throws<SyncException>(() => SyncJson.Read<SyncTextPayloadModel>(Utf8(json)));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Theory]
    [InlineData("""{"format":2,"leader":null,"leaderTimeoutSeconds":null,"bindings":null}""")]
    [InlineData("""{"format":2,"leader":null,"leaderTimeoutSeconds":null,"bindings":null,"futur":true}""")]
    [InlineData("""{"futur":{"a":[1]},"format":3}""")]
    public void Read_WhenNewerFormat_ThenAsksForUpdate(string json)
    {
        var exception = Assert.Throws<SyncException>(() => SyncJson.Read<SyncShortcutsPayloadModel>(Utf8(json)));

        Assert.Equal(SyncMessages.NewerFormat, exception.Message);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Read_WhenFormatBelowCurrent_ThenInvalid(int format)
    {
        var json = $$"""{"format":{{format}},"leader":null,"leaderTimeoutSeconds":null,"bindings":null}""";

        var exception = Assert.Throws<SyncException>(() => SyncJson.Read<SyncShortcutsPayloadModel>(Utf8(json)));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Fact]
    public void Read_WhenTreeDeeperThanMax_ThenRefused()
    {
        var json = Session(SyncJson.MaxDepth);

        var exception = Assert.Throws<SyncException>(() => SyncJson.Read<SyncSessionPayloadModel>(Utf8(json)));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Fact]
    public void Read_WhenTreeWithinMax_ThenDeserialized()
    {
        var payload = SyncJson.Read<SyncSessionPayloadModel>(Utf8(Session(20)));

        Assert.Equal("x", payload.Workspaces[0].Tabs[0].Tree.Axis);
    }

    [Fact]
    public void Read_WhenPairingReplyHeadsDuplicated_ThenRefused()
    {
        var json = """{"format":1,"registrySequence":4,"registryHead":"h","heads":{"session":12,"session":13},"mac":"m"}""";

        var exception = Assert.Throws<SyncException>(() => SyncJson.Read<SyncPairingReplyModel>(Utf8(json)));

        Assert.Equal(SyncMessages.Invalid, exception.Message);
    }

    [Fact]
    public void Read_WhenTypeNotRegistered_ThenBug()
    {
        Assert.Throws<InvalidOperationException>(() => SyncJson.Read<Uri>(Utf8("\"https://example.com\"")));
    }

    private static string Session(int splits)
    {
        var pane = """{"pane":{"id":"p","path":null,"browser":false}}""";
        var tree = pane;
        for (var index = 0; index < splits; index++)
        {
            tree = $$"""{"axis":"x","ratio":0.5,"a":{{tree}},"b":{{pane}}}""";
        }

        return $$"""{"format":1,"active":"w","groups":[],"workspaces":[{"id":"w","name":"Client","group":null,"color":null,"active":"t","tabs":[{"id":"t","name":"Onglet","manual":false,"color":null,"active":"p","tree":{{tree}}}]}]}""";
    }

    private static byte[] Utf8(string json) => Encoding.UTF8.GetBytes(json);
}
