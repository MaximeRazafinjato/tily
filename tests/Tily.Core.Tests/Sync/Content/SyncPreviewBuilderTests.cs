using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncPreviewBuilderTests
{
    [Fact]
    public void Build_WhenPreferencesChange_ThenFlattenedChangedKeysOnly()
    {
        var local = Encoding.UTF8.GetBytes("""{ "format": 1, "appearance": { "fontSize": 14, "ambiance": { "gradient": { "type": "linear" } } } }""");
        var received = Encoding.UTF8.GetBytes("""{ "format": 1, "appearance": { "fontSize": 14, "ambiance": { "gradient": { "type": "radial" } } } }""");

        var preview = SyncPreviewBuilder.Build(Input() with { Categories = [new SyncPreviewCategoryInputModel(SyncCategory.Preferences, 13, local, received)] });
        var category = preview.Categories.Single();

        Assert.Equal(
            ("preferences", 13L, new SyncPreviewChangeModel("appearance.ambiance.gradient.type", "linear", "radial"), 0),
            (category.Category, category.Version, category.Changes.Single(), category.OmittedChanges));
    }

    [Fact]
    public void Build_WhenMoreThanMaxChanges_ThenOmittedCounted()
    {
        var received = Encoding.UTF8.GetBytes("[" + string.Join(',', Enumerable.Range(0, SyncPreviewChanges.MaxChanges + 5)) + "]");

        var preview = SyncPreviewBuilder.Build(Input() with { Categories = [new SyncPreviewCategoryInputModel(SyncCategory.Shortcuts, 2, null, received)] });

        Assert.Equal((SyncPreviewChanges.MaxChanges, 5), (preview.Categories.Single().Changes.Count, preview.Categories.Single().OmittedChanges));
    }

    [Fact]
    public void Build_WhenSessionReceived_ThenCountsRenamesAndNeutralizedPaths()
    {
        var local = SyncSessionFixture.Local();
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(workspaceName: "Client B", path: @"""\\\\attaquant.example\\partage"""), local: local);

        var session = SyncPreviewBuilder.Build(Input() with { LocalSession = local, Session = import, RunningPanes = ["local-pane", "local-browser"], DetachedWindows = 1 }).Session!;

        Assert.Equal(
            (new SyncPreviewCountModel(2, 3), new SyncPreviewCountModel(1, 2), new SyncPreviewRenameModel(SyncSessionItemKind.Workspace, "Client A", "Client B"), @"\\attaquant.…", SyncPathPolicy.NetworkReason, 2, 1),
            (session.Panes, session.BrowserPanes, session.Renames.First(rename => rename.Kind == SyncSessionItemKind.Workspace), session.RewrittenPaths.Single().Shown, session.RewrittenPaths.Single().Reason, session.RunningPanes, session.DetachedWindows));
    }

    [Fact]
    public void Build_WhenNotesAndTextReceived_ThenRenderedVisible()
    {
        var extras = new SyncReceivedExtrasModel
        {
            SessionVersion = 3,
            Notes = new SyncNotesPayloadModel { Format = 1, SessionVersion = 3, Workspaces = [new SyncNotePayloadModel { Id = "w0", Name = "Client A", Note = "col1\tcol2" }], Groups = [] },
            Text = new SyncTextPayloadModel { Format = 1, SessionVersion = 3, Panes = new Dictionary<string, string> { ["w0t0p0"] = string.Join('\n', Enumerable.Range(1, 30).Select(line => $"\u001b[31mligne {line}\u001b[0m")) + "\n\n" } }
        };
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), extras);

        var preview = SyncPreviewBuilder.Build(Input() with { Session = import });
        var text = preview.Text.Single();

        Assert.Equal(
            ("col1→col2", "Client A / onglet 1 / pane 1", 20, "ligne 11", "ligne 30"),
            (preview.Notes.Single().Text, text.Pane, text.Lines.Split('\n').Length, text.Lines.Split('\n')[0], text.Lines.Split('\n')[^1]));
    }

    [Fact]
    public void Build_WhenAddressesAndConflicts_ThenHostsAndCategoryIds()
    {
        var extras = new SyncReceivedExtrasModel
        {
            Addresses = new SyncAddressesPayloadModel { Format = 1, SessionVersion = 0, Urls = new Dictionary<string, string> { ["w0t0p1"] = "https://b.example.com/x", ["w0t1p0"] = "https://a.example.com/y" } }
        };
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), extras);

        var preview = SyncPreviewBuilder.Build(Input() with { Session = import, Conflicts = [SyncCategory.Session] });

        Assert.Equal((2, "a.example.com,b.example.com", "session"), (preview.Addresses!.Panes, string.Join(',', preview.Addresses.Hosts), preview.Conflicts.Single()));
    }

    [Fact]
    public void Build_WhenSourceNameHasInvisibleCharacters_ThenNeutralized()
    {
        var preview = SyncPreviewBuilder.Build(Input() with { FromName = "PORTABLE\u202Eexe" });

        Assert.Equal("PORTABLEexe", preview.From.Name);
    }

    [Fact]
    public void Build_WhenOnlyNotesReceivedOnKeptSession_ThenNoRunningPaneAnnouncedAsStopped()
    {
        var local = SyncSessionFixture.Local();
        var extras = new SyncReceivedExtrasModel
        {
            SessionVersion = 3,
            Notes = new SyncNotesPayloadModel { Format = 1, SessionVersion = 3, Workspaces = [new SyncNotePayloadModel { Id = "w0", Name = "Client A", Note = "note reçue" }], Groups = [] }
        };
        var import = SyncSessionCodec.ImportExtras(local, extras, []);

        var session = SyncPreviewBuilder.Build(Input() with { LocalSession = local, Session = import, RunningPanes = ["local-pane"] }).Session!;

        Assert.Equal(0, session.RunningPanes);
    }

    [Fact]
    public void Build_WhenTextReceivedOnKeptSession_ThenOnlyRenewedRunningPaneAnnouncedAsStopped()
    {
        var local = SyncSessionFixture.Local();
        var extras = new SyncReceivedExtrasModel
        {
            SessionVersion = 3,
            Text = new SyncTextPayloadModel { Format = 1, SessionVersion = 3, Panes = new Dictionary<string, string> { ["w0t0p0"] = "texte reçu" } }
        };
        var import = SyncSessionCodec.ImportExtras(local, extras, []);

        var session = SyncPreviewBuilder.Build(Input() with { LocalSession = local, Session = import, RunningPanes = ["local-pane", "local-browser"] }).Session!;

        Assert.Equal(1, session.RunningPanes);
    }

    private static SyncPreviewInputModel Input() => new() { Id = "apercu", FromName = "PORTABLE", FromFingerprint = "ABCD-EF01" };
}
