using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncSessionCodecMergeTests
{
    [Fact]
    public void Merge_WhenReceivedNameIsNew_ThenAddedAfterLocalWorkspaces()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json(workspaceName: "Client B"));

        var merged = SyncSessionCodec.Merge(SyncSessionFixture.Local(), received)!;

        Assert.Equal(["Client A", "Client B"], merged.Import.Session.Workspaces.Select(workspace => workspace.Name));
    }

    [Fact]
    public void Merge_WhenLocalWorkspaceHasSameName_ThenReplacedByReceived()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json());

        var merged = SyncSessionCodec.Merge(WithPerso(SyncSessionFixture.Local()), received)!;

        var clientA = merged.Import.Session.Workspaces.Single(workspace => workspace.Name == "Client A");
        Assert.Equal((received.Session.Workspaces[0].Id, 3, false), (clientA.Id, clientA.Tabs.SelectMany(tab => SplitTree.Panes(tab.Tree)).Count(), SyncSessionFixture.PanesOf(merged.Import.Session).Any(pane => pane.Id == "local-pane")));
    }

    [Fact]
    public void Merge_WhenLocalWorkspaceHasOtherName_ThenKeptWithItsIdsPathsAndNote()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json());

        var merged = SyncSessionCodec.Merge(WithPerso(SyncSessionFixture.Local()), received)!;

        var perso = merged.Import.Session.Workspaces.Single(workspace => workspace.Name == "Perso");
        var pane = SplitTree.Panes(perso.Tabs[0].Tree).Single();
        Assert.Equal(("local-perso", "perso-pane", SyncSessionFixture.ProjectPath, "note perso", "local-perso"), (perso.Id, pane.Id, pane.Path, perso.Note, merged.Import.Session.Active));
    }

    [Fact]
    public void Merge_WhenEveryLocalWorkspaceIsReplaced_ThenNoMergeOffered()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json());

        var merged = SyncSessionCodec.Merge(SyncSessionFixture.Local(), received);

        Assert.Null(merged);
    }

    [Fact]
    public void Merge_WhenBrowserPanesWouldExceedLimit_ThenRefused()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json(workspaceName: "Client B"));
        var local = WithPerso(SyncSessionFixture.Local(), SyncSessionLimits.MaxBrowserPanes - 2);

        var exception = Assert.Throws<SyncException>(() => SyncSessionCodec.Merge(local, received));

        Assert.Equal(SyncSessionMessages.MergeTooLarge, exception.Message);
    }

    [Fact]
    public void Merge_WhenPanesWouldExceedLimit_ThenRefused()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json(workspaceName: "Client B"));
        var local = WithPerso(SyncSessionFixture.Local(), 0, SyncSessionLimits.MaxPanes - 3);

        var exception = Assert.Throws<SyncException>(() => SyncSessionCodec.Merge(local, received));

        Assert.Equal(SyncSessionMessages.MergeTooLarge, exception.Message);
    }

    [Fact]
    public void Merge_WhenNotValidated_ThenOnlyReceivedItemsQuarantined()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json(workspaceName: "Client B"));

        var merged = SyncSessionCodec.Merge(SyncSessionFixture.Local(), received)!;

        var quarantine = merged.Import.Quarantine;
        var receivedTabs = received.Session.Workspaces.SelectMany(workspace => workspace.Tabs).Select(tab => tab.Id);
        Assert.Equal((received.Session.Workspaces[0].Id, received.Session.Groups[0].Id, true), (quarantine.Workspaces.Single(), quarantine.Groups.Single(), quarantine.Tabs.SequenceEqual(receivedTabs)));
    }

    [Fact]
    public void Merge_WhenGroupHasSameName_ThenKeptWorkspaceFollowsReceivedGroup()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json(workspaceName: "Client B"));

        var merged = SyncSessionCodec.Merge(SyncSessionFixture.Local(), received)!;

        var session = merged.Import.Session;
        Assert.Equal((received.Session.Groups[0].Id, received.Session.Groups[0].Id, 1), (session.Workspaces[0].Group, session.Workspaces[1].Group, session.Groups.Count));
    }

    [Fact]
    public void Merge_WhenNotesNotReceived_ThenLocalNoteAttachedToReceivedHomonym()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json());

        var merged = SyncSessionCodec.Merge(WithPerso(SyncSessionFixture.Local()), received)!;

        Assert.Equal(("note locale", "note perso", 0), (merged.Import.Session.Workspaces.Single(workspace => workspace.Name == "Client A").Note, merged.Import.Session.Workspaces.Single(workspace => workspace.Name == "Perso").Note, merged.Import.NotesKept));
    }

    [Fact]
    public void Merge_WhenNotesReceived_ThenReceivedNoteReplacesHomonymNoteAndLocalNotesKept()
    {
        var notes = new SyncNotesPayloadModel
        {
            Format = 1,
            SessionVersion = 3,
            Workspaces = [new SyncNotePayloadModel { Id = "w0", Name = "Client A", Note = "note reçue" }],
            Groups = []
        };
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json(), new SyncReceivedExtrasModel { SessionVersion = 3, Notes = notes });

        var merged = SyncSessionCodec.Merge(WithPerso(SyncSessionFixture.Local()), received)!;

        var session = merged.Import.Session;
        Assert.Equal(("note reçue", "note perso", received.Session.Workspaces[0].Id), (session.Workspaces.Single(workspace => workspace.Name == "Client A").Note, session.Workspaces.Single(workspace => workspace.Name == "Perso").Note, merged.Import.Quarantine.WorkspaceNotes.Single()));
    }

    [Fact]
    public void Merge_WhenReceivedNamesListed_ThenAddedAndReplacedNamed()
    {
        var received = SyncSessionFixture.Import(SyncSessionFixture.Json());

        var merged = SyncSessionCodec.Merge(WithPerso(SyncSessionFixture.Local()), received)!;

        Assert.Equal((0, "Équipe, Client A"), (merged.Added.Count, string.Join(", ", merged.Replaced)));
    }

    internal static SessionModel WithPerso(SessionModel local, int browsers = 0, int terminals = 1)
    {
        var tabs = Enumerable.Range(0, browsers + terminals).Select(index =>
        {
            var browser = index >= terminals;
            var pane = new PaneModel
            {
                Id = index == 0 ? "perso-pane" : $"perso-pane-{index}",
                Path = SyncSessionFixture.ProjectPath,
                Shell = "powershell",
                Kind = browser ? SessionLimits.BrowserPaneKind : null,
                Url = browser ? "https://example.com/" : null
            };
            return new TabModel { Id = $"perso-tab-{index}", Name = "Onglet", Manual = true, Active = pane.Id, Tree = new SplitNodeModel { Pane = pane } };
        }).ToList();
        local.Workspaces.Add(new WorkspaceModel { Id = "local-perso", Name = "Perso", Tabs = tabs, Active = tabs[0].Id, Note = "note perso" });
        local.Active = "local-perso";
        return local;
    }
}
