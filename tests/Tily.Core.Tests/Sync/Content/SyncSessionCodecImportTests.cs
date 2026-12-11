using System.Text;
using Tily.Core.Browser;
using Tily.Core.Session;
using Tily.Core.Shell;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncSessionCodecImportTests
{
    public static TheoryData<string> ForbiddenIds => new()
    {
        "w0\0p",
        @"..\x",
        "a:b",
        @"C:\x",
        new string('a', 65),
        "W0T0P1",
        "W0",
        ""
    };

    [Theory]
    [MemberData(nameof(ForbiddenIds))]
    public void Import_WhenIdForbiddenOrDuplicated_ThenRefused(string paneId)
    {
        var json = SyncSessionFixture.Json(paneId: paneId);

        Assert.Throws<SyncException>(() => SyncSessionFixture.Import(json));
    }

    [Theory]
    [InlineData(""", "owner": "claude" """, "", "", "")]
    [InlineData(""", "shell": "cmd" """, "", "", "")]
    [InlineData(""", "url": "https://example.com/" """, "", "", "")]
    [InlineData(""", "kind": "browser" """, "", "", "")]
    [InlineData("", """, "owner": "claude" """, "", "")]
    [InlineData("", """, "explorer": true """, "", "")]
    [InlineData("", """, "panel": "git" """, "", "")]
    [InlineData("", "", """, "note": "texte" """, "")]
    [InlineData("", "", """, "expanded": true """, "")]
    [InlineData("", "", "", """, "closed": [] """)]
    [InlineData("", "", "", """, "shells": {} """)]
    [InlineData("", "", "", """, "Shells": {} """)]
    [InlineData("", "", "", """, "editor": "code" """)]
    [InlineData("", "", "", """, "updates": {} """)]
    [InlineData("", "", "", """, "Workspaces": [] """)]
    [InlineData("", "", "", """, "format": 1 """)]
    public void Import_WhenForbiddenMemberPresent_ThenRefused(string pane, string tab, string workspace, string root)
    {
        var json = SyncSessionFixture.Json(pane: pane, tab: tab, workspace: workspace, root: root);

        Assert.Throws<SyncException>(() => SyncSessionFixture.Import(json));
    }

    [Theory]
    [InlineData("Ligne\nsuivante")]
    [InlineData("Client\u202EA")]
    [InlineData("Client\u200BA")]
    [InlineData("Client\u0000A")]
    public void Import_WhenNameHasInvisibleCharacter_ThenRefused(string name)
    {
        var json = SyncSessionFixture.Json(workspaceName: name);

        Assert.Throws<SyncException>(() => SyncSessionFixture.Import(json));
    }

    [Fact]
    public void Import_WhenNameLongerThan100_ThenRefused()
    {
        var json = SyncSessionFixture.Json(workspaceName: new string('n', SessionNames.MaxLength + 1));

        Assert.Throws<SyncException>(() => SyncSessionFixture.Import(json));
    }

    [Theory]
    [InlineData("\"#FFF\"")]
    [InlineData("\"#7C4DFF\"")]
    [InlineData("\"rouge\"")]
    public void Import_WhenColorNotNormalized_ThenRefused(string color)
    {
        var json = SyncSessionFixture.Json(color: color);

        Assert.Throws<SyncException>(() => SyncSessionFixture.Import(json));
    }

    [Theory]
    [InlineData(1, 17, 0)]
    [InlineData(5, 13, 0)]
    [InlineData(1, 9, 9)]
    public void Import_WhenAboveLimits_ThenRefused(int tabs, int panesPerTab, int browsers)
    {
        var payload = SyncSessionFixture.Sized(tabs, panesPerTab, browsers);

        var exception = Assert.Throws<SyncException>(() => SyncSessionCodec.Import(Reread(payload), SyncReceivedExtrasModel.None, null, SyncSessionFixture.Paths, []));

        Assert.Equal(SyncSessionMessages.TooLargeSession, exception.Message);
    }

    [Fact]
    public void Import_WhenAtLimits_ThenAccepted()
    {
        var payload = SyncSessionFixture.Sized(4, SyncSessionLimits.MaxPanesPerTab, SyncSessionLimits.MaxBrowserPanes);

        var import = SyncSessionCodec.Import(Reread(payload), SyncReceivedExtrasModel.None, null, SyncSessionFixture.Paths, []);

        Assert.Equal(SyncSessionLimits.MaxPanes, SyncSessionFixture.PanesOf(import.Session).Count());
    }

    [Theory]
    [InlineData("\"axis\": \"x\", \"ratio\": 0.5", "\"axis\": \"z\", \"ratio\": 0.5")]
    [InlineData("\"axis\": \"x\", \"ratio\": 0.5", "\"axis\": \"x\", \"ratio\": 0.95")]
    [InlineData("\"axis\": \"x\", \"ratio\": 0.5", "\"axis\": \"x\", \"ratio\": 0.5, \"pane\": { \"id\": \"autre\", \"path\": null, \"browser\": false }")]
    [InlineData("\"active\": \"w0\"", "\"active\": \"w9\"")]
    [InlineData("\"group\": \"g0\"", "\"group\": \"g9\"")]
    [InlineData("\"active\": \"w0t0\"", "\"active\": \"w0t1p0\"")]
    public void Import_WhenStructureInconsistent_ThenRefused(string original, string replacement)
    {
        var json = SyncSessionFixture.Json().Replace(original, replacement, StringComparison.Ordinal);

        Assert.Throws<SyncException>(() => SyncSessionFixture.Import(json));
    }

    [Fact]
    public void Import_WhenValid_ThenIdsRegeneratedAndLocalOnlyFieldsReset()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), local: SyncSessionFixture.Local());
        var session = import.Session;
        var panes = SyncSessionFixture.PanesOf(session).ToList();
        var tabs = session.Workspaces.SelectMany(workspace => workspace.Tabs).ToList();
        var positional = new[] { "w0", "g0", "w0t0", "w0t1", "w0t0p0", "w0t0p1", "w0t1p0" };
        var ids = session.Workspaces.Select(workspace => workspace.Id).Concat(session.Groups.Select(group => group.Id)).Concat(tabs.Select(tab => tab.Id)).Concat(panes.Select(pane => pane.Id)).ToList();

        Assert.Equal(
            (false, true, true, true, true, true, true, 300, "favori"),
            (ids.Intersect(positional).Any(),
                ids.All(id => id.Length == 32),
                panes.All(pane => pane.Owner is null && pane.Shell == ShellCatalog.DefaultShellId && pane.Viewport is null),
                tabs.All(tab => tab.Owner is null && !tab.Explorer && tab.Panel is null),
                panes.Where(pane => pane.Kind == SessionLimits.BrowserPaneKind).All(pane => pane.Url == BrowserAddress.Blank),
                session.Closed.Count == 0 && session.Workspaces.All(workspace => workspace.Expanded is null),
                panes.All(pane => pane.Path == SyncSessionFixture.Home),
                session.Sidebar,
                session.Favorites.Single()));
    }

    [Fact]
    public void Import_WhenNotValidated_ThenNamesQuarantined()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json());

        Assert.Equal((1, 1, 2), (import.Quarantine.Workspaces.Count, import.Quarantine.Groups.Count, import.Quarantine.Tabs.Count));
    }

    [Fact]
    public void Import_WhenValidated_ThenNamesNotQuarantined()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), new SyncReceivedExtrasModel { Validate = true });

        Assert.True(import.Quarantine.IsEmpty);
    }

    [Theory]
    [InlineData("\"//h/s\"")]
    [InlineData(@"""\\\\?\\UNC\\h\\s""")]
    [InlineData(@"""\\\\h\\s""")]
    [InlineData("\"C:x\"")]
    [InlineData(@"""Z:\\Code\\tily""")]
    [InlineData(@"""E:\\outil""")]
    [InlineData(@"""D:\\Code\\tmp\\x""")]
    [InlineData(@"""D:\\CodeX\\x""")]
    [InlineData(@"""D:\\Code\\..\\Windows""")]
    public void Import_WhenPathRefused_ThenHomeAndRewrittenWarning(string path)
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(path: path));

        Assert.Equal(
            (SyncSessionFixture.Home, 1, SyncSessionMessages.RewrittenPaths(1)),
            (SyncSessionFixture.PanesOf(import.Session).First().Path, import.RewrittenPaths.Count, import.Warnings.Single()));
    }

    [Fact]
    public void Import_WhenPathUnderRoot_ThenKept()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(path: @"""D:\\Code\\tily"""));

        Assert.Equal(SyncSessionFixture.ProjectPath, SyncSessionFixture.PanesOf(import.Session).First().Path);
    }

    [Fact]
    public void Import_WhenRefusedPath_ThenRawPathNeverShownWhole()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(path: @"""\\\\attaquant.example\\partage\\piege"""));

        Assert.Equal(@"\\attaquant.…", import.RewrittenPaths.Single().Shown);
    }

    private static SyncSessionPayloadModel Reread(SyncSessionPayloadModel payload) => SyncJson.Read<SyncSessionPayloadModel>(SyncJson.Write(payload));
}
