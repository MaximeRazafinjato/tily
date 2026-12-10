using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncQuarantineModelTests
{
    private static readonly SyncQuarantineModel Sample = new()
    {
        Workspaces = ["ws-1"],
        Groups = ["group-1"],
        Tabs = ["tab-1", "tab-2"],
        WorkspaceNotes = ["ws-1"],
        GroupNotes = ["group-1"],
        TextPanes = ["pane-1"],
        UrlPanes = ["pane-2"]
    };

    [Fact]
    public void Count_WhenEveryKindHasIds_ThenSumsThem()
    {
        var count = Sample.Count;

        Assert.Equal((8, false, true), (count, Sample.IsEmpty, SyncQuarantineModel.Empty.IsEmpty));
    }

    [Fact]
    public void Without_WhenIdDiffersOnlyByCase_ThenReleasesItForThatKindOnly()
    {
        var released = Sample.Without(SyncReleaseKind.Workspace, "WS-1");

        Assert.Equal((0, 1), (released.Workspaces.Count, released.WorkspaceNotes.Count));
    }

    [Fact]
    public void Without_WhenPaneText_ThenKeepsPaneUrl()
    {
        var released = Sample.Without(SyncReleaseKind.PaneText, "pane-1").Without(SyncReleaseKind.PaneUrl, "pane-1");

        Assert.Equal((false, true), (released.Contains(SyncReleaseKind.PaneText, "pane-1"), released.Contains(SyncReleaseKind.PaneUrl, "pane-2")));
    }

    [Fact]
    public void Within_WhenSessionLostSomeIds_ThenDropsThem()
    {
        var pruned = Sample.Within(new HashSet<string> { "WS-1", "tab-2", "pane-2" });

        Assert.Equal(["ws-1", "tab-2", "ws-1", "pane-2"], [.. pruned.Workspaces, .. pruned.Tabs, .. pruned.WorkspaceNotes, .. pruned.UrlPanes]);
        Assert.Equal(4, pruned.Count);
    }

    [Fact]
    public void Merge_WhenOverlapping_ThenKeepsEachIdOnce()
    {
        var merged = Sample.Merge(new SyncQuarantineModel { Tabs = ["TAB-1", "tab-3", "..\\x"] });

        Assert.Equal(["tab-1", "tab-2", "tab-3"], merged.Tabs);
    }

    [Fact]
    public void Merge_WhenAKindWouldExceedMax_ThenRefusesInFrench()
    {
        var pending = new SyncQuarantineModel { GroupNotes = ManyIds(SyncQuarantineModel.MaxIdsPerKind) };

        var exception = Assert.Throws<SyncException>(() => pending.Merge(new SyncQuarantineModel { GroupNotes = ["group-new"] }));

        Assert.Equal("Trop d'éléments reçus en attente de validation : réception refusée.", exception.Message);
    }

    [Fact]
    public void Merge_WhenAtMax_ThenKeepsEveryId()
    {
        var pending = new SyncQuarantineModel { GroupNotes = ManyIds(SyncQuarantineModel.MaxIdsPerKind - 1) };

        var merged = pending.Merge(new SyncQuarantineModel { GroupNotes = ["group-new"] });

        Assert.Equal((SyncQuarantineModel.MaxIdsPerKind, "id-0", "group-new"), (merged.GroupNotes.Count, merged.GroupNotes[0], merged.GroupNotes[^1]));
    }

    [Fact]
    public void Normalized_WhenMoreThanMaxIds_ThenNeverDropsAValidId()
    {
        var pending = new SyncQuarantineModel { Tabs = ManyIds(SyncQuarantineModel.MaxIdsPerKind + 10) };

        var normalized = pending.Normalized();

        Assert.Equal((SyncQuarantineModel.MaxIdsPerKind + 10, "id-0"), (normalized.Tabs.Count, normalized.Tabs[0]));
    }

    [Fact]
    public void Within_WhenSession_ThenKeepsIdsOfLiveAndClosedTabs()
    {
        var session = SessionFactory.Initial();
        var liveTab = session.Workspaces[0].Tabs[0];
        var livePane = SplitTree.Panes(liveTab.Tree).Single();
        session.Closed.Add(new ClosedTabModel { WorkspaceId = "ws-closed", Tab = new TabModel { Id = "tab-closed", Tree = new SplitNodeModel { Pane = new PaneModel { Id = "pane-closed" } } } });
        var quarantine = new SyncQuarantineModel { Tabs = [liveTab.Id, "tab-closed", "tab-absent"], TextPanes = [livePane.Id, "pane-closed", "pane-absent"] };

        var kept = quarantine.Within(session);

        Assert.Equal([liveTab.Id, "tab-closed", livePane.Id, "pane-closed"], [.. kept.Tabs, .. kept.TextPanes]);
    }

    [Fact]
    public void ValidatableCount_WhenTextPanesQuarantined_ThenLeavesThemOut()
    {
        var count = Sample.ValidatableCount;

        Assert.Equal(7, count);
    }

    [Fact]
    public void Inherit_WhenOldIdQuarantined_ThenAddsItsSuccessorForThatKindOnly()
    {
        var inherited = Sample.Inherit(SyncReleaseKind.Tab, new Dictionary<string, string> { ["TAB-1"] = "tab-copie", ["tab-absent"] = "tab-libre" });

        Assert.Equal(["tab-1", "tab-2", "tab-copie"], inherited.Tabs);
        Assert.Equal(Sample.WorkspaceNotes, inherited.WorkspaceNotes);
    }

    [Fact]
    public void Inherit_WhenSuccessorInvalidOrAlreadyQuarantined_ThenReturnsSameModel()
    {
        var inherited = Sample.Inherit(SyncReleaseKind.PaneText, new Dictionary<string, string> { ["pane-1"] = "..\\x", ["PANE-1"] = "pane-1" });

        Assert.Same(Sample, inherited);
    }

    [Fact]
    public void Inherit_WhenNoteMergedIntoAnotherWorkspace_ThenNeverReleasesTheSource()
    {
        var inherited = Sample.Inherit(SyncReleaseKind.WorkspaceNote, new Dictionary<string, string> { ["ws-1"] = "ws-local" });

        Assert.Equal(["ws-1", "ws-local"], inherited.WorkspaceNotes);
    }

    [Fact]
    public void Serialize_WhenWritten_ThenOmitsComputedProperties()
    {
        var json = JsonSerializer.Serialize(Sample, SessionRepository.JsonOptions);

        Assert.DoesNotContain("count", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"workspaceNotes\"", json);
    }

    private static IReadOnlyList<string> ManyIds(int count) => Enumerable.Range(0, count).Select(index => $"id-{index}").ToList();
}
