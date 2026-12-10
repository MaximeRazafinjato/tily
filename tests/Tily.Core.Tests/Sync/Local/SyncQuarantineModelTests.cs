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
    public void Serialize_WhenWritten_ThenOmitsComputedProperties()
    {
        var json = JsonSerializer.Serialize(Sample, SessionRepository.JsonOptions);

        Assert.DoesNotContain("count", json, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("\"workspaceNotes\"", json);
    }
}
