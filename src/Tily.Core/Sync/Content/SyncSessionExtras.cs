using System.Text;
using Tily.Core.Browser;
using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

internal sealed class SyncSessionExtras(SyncSessionMap map, SyncReceivedExtrasModel extras, IReadOnlyCollection<string> acceptedUrls, bool renewPanes)
{
    private readonly HashSet<string> _acceptedUrls = new(acceptedUrls, StringComparer.Ordinal);

    public Dictionary<string, string> Text { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> Urls { get; } = new(StringComparer.OrdinalIgnoreCase);

    public Dictionary<string, string> PendingUrls { get; } = new(StringComparer.OrdinalIgnoreCase);

    public List<SyncReceivedNoteModel> Notes { get; } = [];

    public HashSet<string> NotedWorkspaces { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> NotedGroups { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<string> RenamedTabs { get; } = new(StringComparer.OrdinalIgnoreCase);

    public HashSet<SyncCategory> Applied { get; } = [];

    public List<string> Warnings { get; } = [];

    public void Apply()
    {
        if (extras.Addresses is { } addresses)
        {
            ApplyPayload(SyncCategory.Addresses, addresses.SessionVersion, () => ApplyAddresses(addresses), SyncSessionMessages.OtherVersionAddresses, SyncSessionMessages.InvalidAddresses);
        }

        if (extras.Notes is { } notes)
        {
            ApplyPayload(SyncCategory.Notes, notes.SessionVersion, () => ApplyNotes(notes), SyncSessionMessages.OtherVersionNotes, SyncSessionMessages.InvalidNotes);
        }

        if (extras.Text is { } text)
        {
            ApplyPayload(SyncCategory.Text, text.SessionVersion, () => ApplyText(text), SyncSessionMessages.OtherVersionText, SyncSessionMessages.InvalidText);
        }
    }

    private void ApplyPayload(SyncCategory category, long sessionVersion, Func<bool> apply, string otherVersion, string invalid)
    {
        if (sessionVersion != extras.SessionVersion)
        {
            Warnings.Add(otherVersion);
        }
        else if (apply())
        {
            Applied.Add(category);
        }
        else
        {
            Warnings.Add(invalid);
        }
    }

    private bool ApplyAddresses(SyncAddressesPayloadModel addresses)
    {
        if (addresses.Format != SyncJson.CurrentFormat || addresses.Urls.Count > SyncSessionLimits.MaxBrowserPanes)
        {
            return false;
        }

        var targets = new List<(SyncMappedPaneModel Target, string Url)>();
        foreach (var (id, url) in addresses.Urls)
        {
            if (!map.Panes.TryGetValue(id, out var target) || target.Pane.Kind != SessionLimits.BrowserPaneKind || SyncUrlPolicy.Reduce(url) != url)
            {
                return false;
            }

            if (!renewPanes || SyncUrlPolicy.Reduce(target.Pane.Url) != url)
            {
                targets.Add((target, url));
            }
        }

        foreach (var (target, url) in targets)
        {
            var pane = Renew(target);
            var accepted = _acceptedUrls.Contains(url);
            pane.Url = accepted ? url : BrowserAddress.Blank;
            Urls[pane.Id] = url;
            if (!accepted)
            {
                PendingUrls[pane.Id] = url;
            }

            if (!target.Tab.Manual && target.Tab.Active == pane.Id && SyncUrlPolicy.HostOf(url) is { } host)
            {
                target.Tab.Name = SessionNames.Clean(host);
                RenamedTabs.Add(target.Tab.Id);
            }
        }

        return true;
    }

    private bool ApplyNotes(SyncNotesPayloadModel notes)
    {
        if (notes.Format != SyncJson.CurrentFormat || !AreValidNotes(notes.Workspaces, map.Workspaces.ContainsKey) || !AreValidNotes(notes.Groups, map.Groups.ContainsKey))
        {
            return false;
        }

        var workspaceNotes = NotesById(notes.Workspaces);
        foreach (var (id, workspace) in map.Workspaces)
        {
            workspace.Note = workspaceNotes.TryGetValue(id, out var note) ? Received(SyncSessionItemKind.Workspace, workspace.Name, note) : null;
            if (workspace.Note is not null)
            {
                NotedWorkspaces.Add(workspace.Id);
            }
        }

        var groupNotes = NotesById(notes.Groups);
        foreach (var (id, group) in map.Groups)
        {
            group.Note = groupNotes.TryGetValue(id, out var note) ? Received(SyncSessionItemKind.Group, group.Name, note) : null;
            if (group.Note is not null)
            {
                NotedGroups.Add(group.Id);
            }
        }

        return true;
    }

    private static Dictionary<string, string> NotesById(IReadOnlyList<SyncNotePayloadModel> notes) =>
        notes.ToDictionary(note => note.Id, note => note.Note, StringComparer.Ordinal);

    private string? Received(SyncSessionItemKind kind, string name, string note)
    {
        var cleaned = SyncNoteSanitizer.Clean(note);
        if (cleaned.Length == 0)
        {
            return null;
        }

        Notes.Add(new SyncReceivedNoteModel(kind, name, cleaned));
        return cleaned;
    }

    private static bool AreValidNotes(IReadOnlyList<SyncNotePayloadModel> notes, Func<string, bool> exists) =>
        notes.Select(note => note.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == notes.Count
        && notes.All(note => exists(note.Id) && SessionNames.IsValid(note.Name) && note.Note.Length <= SyncSessionLimits.MaxNoteChars);

    private bool ApplyText(SyncTextPayloadModel text)
    {
        if (text.Format != SyncJson.CurrentFormat || text.Panes.Count > SyncSessionLimits.MaxPanes)
        {
            return false;
        }

        var targets = new List<(SyncMappedPaneModel Target, string Text)>();
        long total = 0;
        long cleanedTotal = 0;
        foreach (var (id, content) in text.Panes)
        {
            var bytes = Encoding.UTF8.GetByteCount(content);
            total += bytes;
            if (!map.Panes.TryGetValue(id, out var target) || target.Pane.Kind == SessionLimits.BrowserPaneKind || bytes > SyncSessionLimits.MaxPaneTextBytes || total > SyncSessionLimits.MaxTextBytes)
            {
                return false;
            }

            var cleaned = SyncTextSanitizer.CleanWithin(content, SyncSessionLimits.MaxPaneTextBytes);
            cleanedTotal += cleaned is null ? 0 : Encoding.UTF8.GetByteCount(cleaned);
            if (cleaned is null || cleanedTotal > SyncSessionLimits.MaxTextBytes)
            {
                return false;
            }

            targets.Add((target, cleaned));
        }

        foreach (var (target, cleaned) in targets.Where(entry => entry.Text.Length > 0))
        {
            Text[Renew(target).Id] = cleaned;
        }

        return true;
    }

    private PaneModel Renew(SyncMappedPaneModel target)
    {
        var pane = target.Pane;
        if (!renewPanes)
        {
            return pane;
        }

        var previous = pane.Id;
        pane.Id = SessionFactory.NewId();
        if (target.Tab.Active == previous)
        {
            target.Tab.Active = pane.Id;
        }

        return pane;
    }
}
