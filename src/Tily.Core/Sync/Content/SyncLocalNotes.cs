using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

internal sealed class SyncLocalNotes(SessionModel session, IReadOnlySet<string> notedWorkspaces, IReadOnlySet<string> notedGroups)
{
    private const string Separator = "\n\n";

    private readonly List<(string Name, string Note)> _orphans = [];

    public int Kept { get; private set; }

    public bool Overflow { get; private set; }

    public void Keep(SessionModel? local)
    {
        if (local is null)
        {
            return;
        }

        foreach (var workspace in local.Workspaces.Where(workspace => !string.IsNullOrEmpty(workspace.Note)))
        {
            Attach(workspace.Name, workspace.Note!, session.Workspaces.FirstOrDefault(target => target.Name == workspace.Name), target => target.Id, target => target.Note, (target, note) => target.Note = note, notedWorkspaces);
        }

        foreach (var group in local.Groups.Where(group => !string.IsNullOrEmpty(group.Note)))
        {
            Attach(group.Name, group.Note!, session.Groups.FirstOrDefault(target => target.Name == group.Name), target => target.Id, target => target.Note, (target, note) => target.Note = note, notedGroups);
        }

        AppendOrphans();
    }

    private void Attach<T>(string name, string note, T? target, Func<T, string> idOf, Func<T, string?> noteOf, Action<T, string> setNote, IReadOnlySet<string> noted) where T : class
    {
        if (target is not null && noted.Contains(idOf(target)))
        {
            return;
        }

        if (target is not null && noteOf(target) is null)
        {
            setNote(target, note);
            return;
        }

        _orphans.Add((name, note));
    }

    private void AppendOrphans()
    {
        var active = session.Workspaces.FirstOrDefault(workspace => workspace.Id == session.Active);
        if (active is null)
        {
            return;
        }

        foreach (var (name, note) in _orphans)
        {
            var block = SyncSessionMessages.KeptNoteHeader(name) + "\n" + note;
            var combined = string.IsNullOrEmpty(active.Note) ? block : active.Note + Separator + block;
            if (combined.Length > SyncSessionLimits.MaxNoteChars)
            {
                Overflow = true;
                continue;
            }

            active.Note = combined;
            Kept++;
        }
    }
}
