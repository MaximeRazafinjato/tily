using System.Text;
using Tily.Core.Appearance;
using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

internal sealed class SyncSessionExporter(SessionModel session, SyncExportContextModel context)
{
    public const string BrowserName = "Navigateur";

    private readonly Dictionary<string, string> _localIds = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _groupIds = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, string> _urls = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _text = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string> _localText = new(context.Text, StringComparer.OrdinalIgnoreCase);
    private readonly string _home = SyncPathPolicy.Normalize(context.Paths.Home);
    private long _textBytes;

    public SyncSessionExportModel Export()
    {
        if (session.Workspaces.Count == 0)
        {
            throw new SyncException(SyncSessionMessages.EmptySession);
        }

        var groups = session.Groups.Select(ExportGroup).ToList();
        var workspaces = session.Workspaces.Select(ExportWorkspace).ToList();
        var payload = new SyncSessionPayloadModel
        {
            Format = SyncJson.CurrentFormat,
            Active = ActiveOf(session.Workspaces, workspace => workspace.Id, session.Active, SyncSessionMap.WorkspaceId),
            Groups = groups,
            Workspaces = workspaces
        };
        if (!SyncSessionPayloadReader.IsWithinLimits(payload))
        {
            throw new SyncException(SyncSessionMessages.ExportTooLarge);
        }

        return new SyncSessionExportModel(
            payload,
            new SyncAddressesPayloadModel { Format = SyncJson.CurrentFormat, SessionVersion = context.SessionVersion, Urls = _urls },
            ExportNotes(),
            new SyncTextPayloadModel { Format = SyncJson.CurrentFormat, SessionVersion = context.SessionVersion, Panes = _text },
            _localIds);
    }

    private SyncGroupPayloadModel ExportGroup(WorkspaceGroupModel group, int index)
    {
        var id = SyncSessionMap.GroupId(index);
        _localIds[id] = group.Id;
        _groupIds[group.Id] = id;
        return new SyncGroupPayloadModel { Id = id, Name = SessionNames.Clean(group.Name), Color = HexColor.Normalize(group.Color), Collapsed = group.Collapsed };
    }

    private SyncWorkspacePayloadModel ExportWorkspace(WorkspaceModel workspace, int workspaceIndex)
    {
        var id = SyncSessionMap.WorkspaceId(workspaceIndex);
        _localIds[id] = workspace.Id;
        return new SyncWorkspacePayloadModel
        {
            Id = id,
            Name = SessionNames.Clean(workspace.Name),
            Group = workspace.Group is not null && _groupIds.TryGetValue(workspace.Group, out var group) ? group : null,
            Color = HexColor.Normalize(workspace.Color),
            Active = ActiveOf(workspace.Tabs, tab => tab.Id, workspace.Active, tabIndex => SyncSessionMap.TabId(workspaceIndex, tabIndex)),
            Tabs = workspace.Tabs.Select((tab, tabIndex) => ExportTab(tab, workspaceIndex, tabIndex)).ToList()
        };
    }

    private SyncTabPayloadModel ExportTab(TabModel tab, int workspaceIndex, int tabIndex)
    {
        var id = SyncSessionMap.TabId(workspaceIndex, tabIndex);
        _localIds[id] = tab.Id;
        var panes = SplitTree.Panes(tab.Tree).ToList();
        var paneIndex = 0;
        return new SyncTabPayloadModel
        {
            Id = id,
            Name = NameOf(tab, panes),
            Manual = tab.Manual,
            Color = HexColor.Normalize(tab.Color),
            Active = ActiveOf(panes, pane => pane.Id, tab.Active, activeIndex => SyncSessionMap.PaneId(workspaceIndex, tabIndex, activeIndex)),
            Tree = ExportNode(tab.Tree, () => SyncSessionMap.PaneId(workspaceIndex, tabIndex, paneIndex++))
        };
    }

    private SyncNodePayloadModel ExportNode(SplitNodeModel node, Func<string> nextPaneId)
    {
        if (node.Pane is { } pane)
        {
            return new SyncNodePayloadModel { Pane = ExportPane(pane, nextPaneId()) };
        }

        var first = ExportNode(node.A!, nextPaneId);
        var second = ExportNode(node.B!, nextPaneId);
        return new SyncNodePayloadModel { Axis = node.Axis, Ratio = node.Ratio, A = first, B = second };
    }

    private SyncPanePayloadModel ExportPane(PaneModel pane, string id)
    {
        _localIds[id] = pane.Id;
        var browser = pane.Kind == SessionLimits.BrowserPaneKind;
        if (browser && context.Addresses && SyncUrlPolicy.Reduce(pane.Url) is { } url)
        {
            _urls[id] = url;
        }

        if (!browser && _localText.TryGetValue(pane.Id, out var text))
        {
            AddText(id, text);
        }

        return new SyncPanePayloadModel { Id = id, Path = SharedPath(pane.Path), Browser = browser };
    }

    private string? SharedPath(string? path)
    {
        if (string.IsNullOrEmpty(path) || string.Equals(SyncPathPolicy.Normalize(path), _home, StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        return SyncPathPolicy.IsShareable(path, context.Paths) ? path : null;
    }

    private string NameOf(TabModel tab, IReadOnlyList<PaneModel> panes)
    {
        var active = panes.FirstOrDefault(pane => pane.Id == tab.Active);
        if (tab.Manual || active?.Kind != SessionLimits.BrowserPaneKind)
        {
            return SessionNames.Clean(tab.Name);
        }

        return (context.Addresses ? SyncUrlPolicy.HostOf(SyncUrlPolicy.Reduce(active.Url)) : null) ?? BrowserName;
    }

    private void AddText(string id, string text)
    {
        var cleaned = SyncTextSanitizer.Clean(TailWithin(text, SyncSessionLimits.MaxPaneTextBytes));
        var bytes = Encoding.UTF8.GetByteCount(cleaned);
        if (cleaned.Length == 0 || _textBytes + bytes > SyncSessionLimits.MaxTextBytes)
        {
            return;
        }

        _text[id] = cleaned;
        _textBytes += bytes;
    }

    private SyncNotesPayloadModel ExportNotes()
    {
        var map = SyncSessionMap.Of(session);
        return new SyncNotesPayloadModel
        {
            Format = SyncJson.CurrentFormat,
            SessionVersion = context.SessionVersion,
            Workspaces = map.Workspaces.Select(entry => NoteOf(entry.Key, entry.Value.Name, entry.Value.Note)).OfType<SyncNotePayloadModel>().ToList(),
            Groups = map.Groups.Select(entry => NoteOf(entry.Key, entry.Value.Name, entry.Value.Note)).OfType<SyncNotePayloadModel>().ToList()
        };
    }

    private static SyncNotePayloadModel? NoteOf(string id, string name, string? note) =>
        SyncNoteSanitizer.Clean(note) is { Length: > 0 } cleaned ? new SyncNotePayloadModel { Id = id, Name = SessionNames.Clean(name), Note = cleaned } : null;

    private static string ActiveOf<T>(IReadOnlyList<T> items, Func<T, string> idOf, string active, Func<int, string> positional) =>
        positional(Math.Max(0, items.ToList().FindIndex(item => idOf(item) == active)));

    internal static string TailWithin(string text, int maxBytes)
    {
        if (Encoding.UTF8.GetByteCount(text) <= maxBytes)
        {
            return text;
        }

        var bytes = 0;
        var start = text.Length;
        while (start > 0)
        {
            var step = start > 1 && char.IsLowSurrogate(text[start - 1]) && char.IsHighSurrogate(text[start - 2]) ? 2 : 1;
            var size = Encoding.UTF8.GetByteCount(text.AsSpan(start - step, step));
            if (bytes + size > maxBytes)
            {
                break;
            }

            bytes += size;
            start -= step;
        }

        return text[start..];
    }
}
