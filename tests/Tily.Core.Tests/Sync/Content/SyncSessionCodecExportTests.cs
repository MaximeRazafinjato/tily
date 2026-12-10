using System.Text;
using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncSessionCodecExportTests
{
    [Fact]
    public void Export_WhenSession_ThenPositionalIdsMappedToLocalIds()
    {
        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context());
        var workspace = export.Session.Workspaces.Single();

        Assert.Equal(
            ("w0", "g0", "g0", "w0t0", "w0t1p0", "local-browser", "local-group"),
            (workspace.Id, export.Session.Groups.Single().Id, workspace.Group, workspace.Active, workspace.Tabs[1].Active, export.LocalIds["w0t1p0"], export.LocalIds["g0"]));
    }

    [Fact]
    public void Export_WhenPathsOutsideRootsOrHome_ThenNotSent()
    {
        var local = SyncSessionFixture.Local();
        SplitTree.Panes(local.Workspaces[0].Tabs[0].Tree).Single().Path = @"E:\Secret";

        var export = SyncSessionCodec.Export(local, Context());

        Assert.All(export.Session.Workspaces[0].Tabs, tab => Assert.Null(SyncSessionPayloadPanes(tab).Single().Path));
    }

    [Fact]
    public void Export_WhenPathUnderRoot_ThenSent()
    {
        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context());

        Assert.Equal(SyncSessionFixture.ProjectPath, SyncSessionPayloadPanes(export.Session.Workspaces[0].Tabs[0]).Single().Path);
    }

    [Theory]
    [InlineData(false, SyncSessionCodec.BrowserName, 0)]
    [InlineData(true, "docs.example.com", 1)]
    public void Export_WhenAutomaticBrowserTab_ThenNamedAfterHostOnlyWithAddresses(bool addresses, string expectedName, int expectedUrls)
    {
        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context(addresses));

        Assert.Equal((expectedName, expectedUrls), (export.Session.Workspaces[0].Tabs[1].Name, export.Addresses.Urls.Count));
    }

    [Fact]
    public void Export_WhenAutomaticBrowserTabHostLongerThanNameLimit_ThenNameTruncatedAndAcceptedByImport()
    {
        var host = $"{new string('a', 60)}.{new string('b', 60)}.example.com";
        var local = SyncSessionFixture.Local();
        SplitTree.Panes(local.Workspaces[0].Tabs[1].Tree).Single().Url = $"https://{host}/page";

        var export = SyncSessionCodec.Export(local, Context(true));
        var imported = SyncSessionCodec.Import(SyncJson.Read<SyncSessionPayloadModel>(SyncJson.Write(export.Session)), SyncReceivedExtrasModel.None, null, SyncSessionFixture.Paths, []);

        Assert.Equal(host[..SessionNames.MaxLength], imported.Session.Workspaces[0].Tabs[1].Name);
    }

    [Fact]
    public void Export_WhenAddressesChecked_ThenUrlReducedToHostAndPath()
    {
        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context(true));

        Assert.Equal("https://docs.example.com/guide", export.Addresses.Urls["w0t1p0"]);
    }

    [Fact]
    public void Export_WhenPaneText_ThenSanitizedAndLimitedToSessionPanes()
    {
        var text = new Dictionary<string, string> { ["local-pane"] = "a\u001b]52;c;?\u0007b", ["pane-fermé"] = "ancien", ["local-browser"] = "navigateur" };

        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context(text: text));

        Assert.Equal(("ab", 1, 12L), (export.Text.Panes["w0t0p0"], export.Text.Panes.Count, export.Text.SessionVersion));
    }

    [Fact]
    public void Export_WhenPaneTextAboveLimit_ThenTailKept()
    {
        var text = new Dictionary<string, string> { ["local-pane"] = new string('a', SyncSessionLimits.MaxPaneTextBytes) + "fin" };

        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context(text: text));

        Assert.Equal((SyncSessionLimits.MaxPaneTextBytes, true), (export.Text.Panes["w0t0p0"].Length, export.Text.Panes["w0t0p0"].EndsWith("fin", StringComparison.Ordinal)));
    }

    [Fact]
    public void Export_WhenPaneTextExpandsAboveLimitOnceSanitized_ThenSentWithinLimitAndAcceptedByImport()
    {
        var expanding = string.Concat(Enumerable.Repeat("\u001b[512C", SyncSessionLimits.MaxPaneTextBytes / 6));
        var text = new Dictionary<string, string> { ["local-pane"] = expanding };

        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context(text: text));
        var extras = new SyncReceivedExtrasModel { SessionVersion = 12, Text = export.Text };
        var imported = SyncSessionCodec.Import(SyncJson.Read<SyncSessionPayloadModel>(SyncJson.Write(export.Session)), extras, null, SyncSessionFixture.Paths, []);

        Assert.Equal(
            (SyncSessionLimits.MaxPaneTextBytes, 1),
            (Encoding.UTF8.GetByteCount(export.Text.Panes["w0t0p0"]), imported.Text.Count));
    }

    [Fact]
    public void Export_WhenWorkspaceNote_ThenNotesPayloadOnly()
    {
        var export = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context());

        Assert.Equal(("w0", "note locale", 0), (export.Notes.Workspaces.Single().Id, export.Notes.Workspaces.Single().Note, export.Notes.Groups.Count));
    }

    [Fact]
    public void Export_WhenTooManyPanes_ThenRefused()
    {
        var local = SyncSessionFixture.Local();
        var tab = local.Workspaces[0].Tabs[0];
        tab.Tree = Enumerable.Range(1, SyncSessionLimits.MaxPanesPerTab).Aggregate(tab.Tree, (tree, index) =>
            new SplitNodeModel { Axis = "x", Ratio = 0.5, A = tree, B = new SplitNodeModel { Pane = new PaneModel { Id = $"extra-{index}", Path = SyncSessionFixture.Home, Shell = "powershell" } } });

        var exception = Assert.Throws<SyncException>(() => SyncSessionCodec.Export(local, Context()));

        Assert.Equal(SyncSessionMessages.ExportTooLarge, exception.Message);
    }

    [Fact]
    public void Export_WhenRoundTripThroughImport_ThenSamePayload()
    {
        var first = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context());
        var imported = SyncSessionCodec.Import(SyncJson.Read<SyncSessionPayloadModel>(SyncJson.Write(first.Session)), SyncReceivedExtrasModel.None, null, SyncSessionFixture.Paths, []);

        var second = SyncSessionCodec.Export(imported.Session, Context());

        Assert.Equal(SyncJson.Write(first.Session), SyncJson.Write(second.Session));
    }

    [Fact]
    public void StructureFingerprint_WhenOnlyPathsRatiosActiveOrAutomaticNamesChange_ThenUnchanged()
    {
        var payload = SyncSessionFixture.Payload(SyncSessionFixture.Json());
        var changed = SyncSessionFixture.Payload(SyncSessionFixture.Json(path: @"""D:\\Code\\tily""").Replace("\"ratio\": 0.5", "\"ratio\": 0.3", StringComparison.Ordinal).Replace("\"name\": \"Site\"", "\"name\": \"Autre site\"", StringComparison.Ordinal));

        Assert.Equal(SyncSessionCodec.StructureFingerprint(payload), SyncSessionCodec.StructureFingerprint(changed));
    }

    [Fact]
    public void StructureFingerprint_WhenManualNameChanges_ThenDifferent()
    {
        var payload = SyncSessionFixture.Payload(SyncSessionFixture.Json());
        var renamed = SyncSessionFixture.Payload(SyncSessionFixture.Json(workspaceName: "Client B"));

        Assert.NotEqual(SyncSessionCodec.StructureFingerprint(payload), SyncSessionCodec.StructureFingerprint(renamed));
    }

    [Fact]
    public void NotesFingerprint_WhenOnlySessionVersionChanges_ThenUnchanged()
    {
        var notes = SyncSessionCodec.Export(SyncSessionFixture.Local(), Context()).Notes;

        Assert.Equal(SyncSessionCodec.NotesFingerprint(notes), SyncSessionCodec.NotesFingerprint(notes with { SessionVersion = 99 }));
    }

    private static SyncExportContextModel Context(bool addresses = false, IReadOnlyDictionary<string, string>? text = null) =>
        new(SyncSessionFixture.Paths, addresses, text ?? new Dictionary<string, string>(), 12);

    private static IEnumerable<SyncPanePayloadModel> SyncSessionPayloadPanes(SyncTabPayloadModel tab) => PanesOf(tab.Tree);

    private static IEnumerable<SyncPanePayloadModel> PanesOf(SyncNodePayloadModel node) =>
        node.Pane is { } pane ? [pane] : PanesOf(node.A!).Concat(PanesOf(node.B!));
}
