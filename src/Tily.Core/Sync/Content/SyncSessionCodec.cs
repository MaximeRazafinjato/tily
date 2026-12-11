using System.Globalization;
using Tily.Core.Session;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Content;

public static class SyncSessionCodec
{
    public const string BrowserName = SyncSessionExporter.BrowserName;

    public static SyncSessionExportModel Export(SessionModel session, SyncExportContextModel context) =>
        new SyncSessionExporter(session, context).Export();

    public static SyncSessionImportModel Import(SyncSessionPayloadModel received, SyncReceivedExtrasModel extras, SessionModel? local, SyncPathContextModel paths, IReadOnlyCollection<string> acceptedUrls) =>
        SyncSessionImporter.Import(received, extras, local, paths, acceptedUrls);

    public static SyncSessionImportModel ImportExtras(SessionModel local, SyncReceivedExtrasModel extras, IReadOnlyCollection<string> acceptedUrls) =>
        SyncSessionImporter.ImportExtras(local, extras, acceptedUrls);

    public static SyncSessionMergeModel? Merge(SessionModel local, SyncSessionImportModel received) =>
        SyncSessionMerger.Merge(local, received);

    public static string StructureFingerprint(SyncSessionPayloadModel session)
    {
        var groups = session.Groups.Select((group, index) => (group.Id, index)).ToDictionary(entry => entry.Id, entry => entry.index.ToString(CultureInfo.InvariantCulture), StringComparer.Ordinal);
        var shape = session with
        {
            Active = string.Empty,
            Groups = session.Groups.Select(group => group with { Id = string.Empty, Collapsed = false }).ToList(),
            Workspaces = session.Workspaces.Select(workspace => workspace with
            {
                Id = string.Empty,
                Active = string.Empty,
                Group = workspace.Group is null ? null : groups.GetValueOrDefault(workspace.Group, string.Empty),
                Tabs = workspace.Tabs.Select(tab => tab with { Id = string.Empty, Active = string.Empty, Name = tab.Manual ? tab.Name : string.Empty, Tree = ShapeOf(tab.Tree) }).ToList()
            }).ToList()
        };
        return SyncHex.Hash(SyncJson.Write(shape));
    }

    public static string NotesFingerprint(SyncNotesPayloadModel notes) => SyncHex.Hash(SyncJson.Write(notes with { SessionVersion = 0 }));

    private static SyncNodePayloadModel ShapeOf(SyncNodePayloadModel node) =>
        node.Pane is { } pane
            ? new SyncNodePayloadModel { Pane = pane with { Id = string.Empty, Path = null } }
            : node with { Ratio = null, A = node.A is null ? null : ShapeOf(node.A), B = node.B is null ? null : ShapeOf(node.B) };
}
