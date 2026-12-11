using Tily.Core.Browser;
using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncSessionCodecExtrasTests
{
    private const long SessionVersion = 12;
    private const string Url = "https://docs.example.com/guide";
    private const string OtherUrl = "https://docs.example.com/autre";

    [Fact]
    public void Import_WhenAddressReceived_ThenPendingQuarantinedAndAutomaticTabNamedAfterHost()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(addresses: Addresses(("w0t1p0", Url))));
        var siteTab = import.Session.Workspaces[0].Tabs[1];
        var pane = SplitTree.Panes(siteTab.Tree).Single();

        Assert.Equal(
            (BrowserAddress.Blank, Url, pane.Id, "docs.example.com", true),
            (pane.Url, import.PendingUrls[pane.Id], import.Quarantine.UrlPanes.Single(), siteTab.Name, import.Applied.Contains(SyncCategory.Addresses)));
    }

    [Fact]
    public void Import_WhenAddressAlreadyAccepted_ThenLoadedWithoutPending()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(addresses: Addresses(("w0t1p0", Url))), acceptedUrls: [Url]);
        var pane = SplitTree.Panes(import.Session.Workspaces[0].Tabs[1].Tree).Single();

        Assert.Equal((Url, 0), (pane.Url, import.PendingUrls.Count));
    }

    [Theory]
    [InlineData("w0t1p0", "file://serveur/partage/page.html")]
    [InlineData("w0t1p0", "file:///C:/Users/test/page.html")]
    [InlineData("w0t1p0", "https://docs.example.com/guide?token=secret")]
    [InlineData("w0t1p0", "https://localhost/")]
    [InlineData("w0t0p0", "https://docs.example.com/guide")]
    [InlineData("inconnu", "https://docs.example.com/guide")]
    public void Import_WhenAddressRefused_ThenAddressesIgnoredWithWarning(string paneId, string url)
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(addresses: Addresses((paneId, url))));

        Assert.Equal(
            (0, SyncSessionMessages.InvalidAddresses, false),
            (import.PendingUrls.Count + import.Urls.Count, import.Warnings.Single(), import.Applied.Contains(SyncCategory.Addresses)));
    }

    [Fact]
    public void Import_WhenAddressesForOtherSessionVersion_ThenIgnoredWithWarning()
    {
        var addresses = Addresses(("w0t1p0", Url)) with { SessionVersion = SessionVersion - 1 };

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(addresses: addresses));

        Assert.Equal((0, SyncSessionMessages.OtherVersionAddresses), (import.Urls.Count, import.Warnings.Single()));
    }

    [Fact]
    public void Import_WhenTextHasDangerousSequences_ThenNeutralizedAndAlwaysQuarantined()
    {
        var text = "début\u001b]52;c;?\u0007\u009d52;c;?\u0007\u001b]6973;exec;calc\u0007\u001b[8mcaché\u001b[0m fin";

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(text: Text(("w0t0p0", text)), validate: true));
        var pane = SyncSessionFixture.PanesOf(import.Session).First();

        Assert.Equal(("débutcaché\u001b[0m fin", pane.Id), (import.Text[pane.Id], import.Quarantine.TextPanes.Single()));
    }

    [Theory]
    [InlineData("w0t1p0")]
    [InlineData("inconnu")]
    public void Import_WhenTextTargetsBrowserOrUnknownPane_ThenIgnoredWithWarning(string paneId)
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(text: Text((paneId, "texte"))));

        Assert.Equal((0, SyncSessionMessages.InvalidText), (import.Text.Count, import.Warnings.Single()));
    }

    [Fact]
    public void Import_WhenPaneTextAboveLimit_ThenIgnoredWithWarning()
    {
        var text = new string('x', SyncSessionLimits.MaxPaneTextBytes + 1);

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(text: Text(("w0t0p0", text))));

        Assert.Equal((0, SyncSessionMessages.InvalidText), (import.Text.Count, import.Warnings.Single()));
    }

    [Fact]
    public void Import_WhenPaneTextExpandsAboveLimitOnceSanitized_ThenIgnoredWithWarning()
    {
        var text = string.Concat(Enumerable.Repeat("\u001b[512C", SyncSessionLimits.MaxPaneTextBytes / 6));

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(text: Text(("w0t0p0", text))));

        Assert.Equal((0, SyncSessionMessages.InvalidText), (import.Text.Count, import.Warnings.Single()));
    }

    [Fact]
    public void Import_WhenNotesReceived_ThenAttachedByIdSanitizedAndQuarantined()
    {
        var notes = Notes([("w0", "Client A", "ligne\u202E un\r\nligne deux")], [("g0", "Équipe", "note du groupe")]);

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(notes: notes));
        var workspace = import.Session.Workspaces.Single();
        var group = import.Session.Groups.Single();

        Assert.Equal(
            ("ligne un\nligne deux", "note du groupe", workspace.Id, group.Id, 2),
            (workspace.Note, group.Note, import.Quarantine.WorkspaceNotes.Single(), import.Quarantine.GroupNotes.Single(), import.Notes.Count));
    }

    [Theory]
    [InlineData("w9", "Client A")]
    [InlineData("w0", "Client\nA")]
    public void Import_WhenNotesInvalid_ThenIgnoredWithWarning(string id, string name)
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(notes: Notes([(id, name, "texte")], [])));

        Assert.Equal((null, SyncSessionMessages.InvalidNotes), (import.Session.Workspaces.Single().Note, import.Warnings.Single()));
    }

    [Fact]
    public void Import_WhenLocalNoteHasNoMatchingWorkspace_ThenAppendedVisiblyToActiveWorkspace()
    {
        var local = SyncSessionFixture.Local();
        local.Workspaces[0].Name = "Ancien client";

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), local: local);

        Assert.Equal(
            ("--- Note conservée de « Ancien client » ---\nnote locale", 1),
            (import.Session.Workspaces.Single().Note, import.NotesKept));
    }

    [Fact]
    public void Import_WhenLocalNoteMatchesWorkspaceByName_ThenKeptInPlace()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), local: SyncSessionFixture.Local());

        Assert.Equal(("note locale", 0), (import.Session.Workspaces.Single().Note, import.NotesKept));
    }

    [Fact]
    public void Import_WhenReceivedNoteSupersedesLocalNote_ThenLocalNoteNotAppended()
    {
        var notes = Notes([("w0", "Client A", "note reçue")], []);

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(notes: notes), SyncSessionFixture.Local());

        Assert.Equal(("note reçue", 0), (import.Session.Workspaces.Single().Note, import.NotesKept));
    }

    [Fact]
    public void Import_WhenNoteClearedOnSender_ThenLocalNoteOfSameWorkspaceCleared()
    {
        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(notes: Notes([], [])), SyncSessionFixture.Local());

        Assert.Equal((null, 0, true), (import.Session.Workspaces.Single().Note, import.NotesKept, import.Applied.Contains(SyncCategory.Notes)));
    }

    [Fact]
    public void Import_WhenNotesReceivedAndLocalNoteHasNoMatchingWorkspace_ThenAppendedVisiblyAfterReceivedNote()
    {
        var local = SyncSessionFixture.Local();
        local.Workspaces[0].Name = "Ancien client";

        var import = SyncSessionFixture.Import(SyncSessionFixture.Json(), Extras(notes: Notes([("w0", "Client A", "note reçue")], [])), local);

        Assert.Equal(
            ("note reçue\n\n--- Note conservée de « Ancien client » ---\nnote locale", 1),
            (import.Session.Workspaces.Single().Note, import.NotesKept));
    }

    [Fact]
    public void ImportExtras_WhenNoteClearedOnSender_ThenLocalNotesCleared()
    {
        var local = SyncSessionFixture.Local();
        local.Groups[0].Note = "note du groupe";

        var import = SyncSessionCodec.ImportExtras(local, Extras(notes: Notes([], [])), []);

        Assert.Equal(
            (null, null, 0, 0),
            (import.Session.Workspaces.Single().Note, import.Session.Groups.Single().Note, import.Quarantine.WorkspaceNotes.Count, import.Quarantine.GroupNotes.Count));
    }

    [Fact]
    public void ImportExtras_WhenNotesReceived_ThenLocalStructureKeptAndNoteReplaced()
    {
        var local = SyncSessionFixture.Local();

        var import = SyncSessionCodec.ImportExtras(local, Extras(notes: Notes([("w0", "Client A", "note reçue")], [])), []);
        var workspace = import.Session.Workspaces.Single();

        Assert.Equal(
            ("local-ws", "note reçue", "note locale", "local-pane"),
            (workspace.Id, workspace.Note, local.Workspaces[0].Note, SyncSessionFixture.PanesOf(import.Session).First().Id));
    }

    [Fact]
    public void ImportExtras_WhenTextReceived_ThenPaneRenewedSoLocalTextIsNeverOverwritten()
    {
        var import = SyncSessionCodec.ImportExtras(SyncSessionFixture.Local(), Extras(text: Text(("w0t0p0", "texte reçu"))), []);
        var tab = import.Session.Workspaces[0].Tabs[0];
        var pane = SplitTree.Panes(tab.Tree).Single();

        Assert.Equal(
            (false, pane.Id, "texte reçu", pane.Id),
            (pane.Id == "local-pane", tab.Active, import.Text[pane.Id], import.Quarantine.TextPanes.Single()));
    }

    [Fact]
    public void ImportExtras_WhenAddressReceived_ThenBrowserPaneRenewedAndTabQuarantined()
    {
        var import = SyncSessionCodec.ImportExtras(SyncSessionFixture.Local(), Extras(addresses: Addresses(("w0t1p0", OtherUrl))), []);
        var tab = import.Session.Workspaces[0].Tabs[1];
        var pane = SplitTree.Panes(tab.Tree).Single();

        Assert.Equal(
            (false, "docs.example.com", tab.Id, OtherUrl),
            (pane.Id == "local-browser", tab.Name, import.Quarantine.Tabs.Single(), import.PendingUrls[pane.Id]));
    }

    [Fact]
    public void ImportExtras_WhenReceivedAddressIsLocalAddress_ThenBrowserPaneKeptUntouched()
    {
        var import = SyncSessionCodec.ImportExtras(SyncSessionFixture.Local(), Extras(addresses: Addresses(("w0t1p0", Url))), []);
        var tab = import.Session.Workspaces[0].Tabs[1];
        var pane = SplitTree.Panes(tab.Tree).Single();

        Assert.Equal(
            ("local-browser", "https://docs.example.com/guide?token=x", "Titre de la page", 0, 0, 0, true),
            (pane.Id, pane.Url, tab.Name, import.PendingUrls.Count, import.Quarantine.UrlPanes.Count, import.Quarantine.Tabs.Count, import.Applied.Contains(SyncCategory.Addresses)));
    }

    private static SyncReceivedExtrasModel Extras(SyncAddressesPayloadModel? addresses = null, SyncNotesPayloadModel? notes = null, SyncTextPayloadModel? text = null, bool validate = false) =>
        new() { SessionVersion = SessionVersion, Addresses = addresses, Notes = notes, Text = text, Validate = validate };

    private static SyncAddressesPayloadModel Addresses(params (string Pane, string Url)[] urls) =>
        new() { Format = 1, SessionVersion = SessionVersion, Urls = urls.ToDictionary(entry => entry.Pane, entry => entry.Url) };

    private static SyncTextPayloadModel Text(params (string Pane, string Text)[] panes) =>
        new() { Format = 1, SessionVersion = SessionVersion, Panes = panes.ToDictionary(entry => entry.Pane, entry => entry.Text) };

    private static SyncNotesPayloadModel Notes(IEnumerable<(string Id, string Name, string Note)> workspaces, IEnumerable<(string Id, string Name, string Note)> groups) =>
        new()
        {
            Format = 1,
            SessionVersion = SessionVersion,
            Workspaces = workspaces.Select(note => new SyncNotePayloadModel { Id = note.Id, Name = note.Name, Note = note.Note }).ToList(),
            Groups = groups.Select(note => new SyncNotePayloadModel { Id = note.Id, Name = note.Name, Note = note.Note }).ToList()
        };
}
