using System.Text;
using System.Text.RegularExpressions;
using Tily.Core.Session;

namespace Tily.Core.Sync.Content;

public static partial class SyncPreviewBuilder
{
    public const int TextLines = 20;
    public const int MaxTextShown = 4000;
    public const int MaxFingerprintShown = 64;

    public static SyncPreviewModel Build(SyncPreviewInputModel input)
    {
        var import = input.Session;
        var merge = input.Merge is { } merged && input.LocalSession is { } local ? SyncPreviewSession.OfMerge(local, merged, input.RunningPanes, input.DetachedWindows) : null;
        return new SyncPreviewModel(
            input.Id,
            new SyncPreviewSourceModel(SyncPreviewSession.Name(input.FromName), SyncVisibleText.Of(input.FromFingerprint, MaxFingerprintShown)),
            input.Automatic,
            input.Categories.Select(CategoryOf).ToList(),
            import is null ? null : SyncPreviewSession.Of(input.LocalSession, import, input.RunningPanes, input.DetachedWindows),
            merge,
            input.MergeRefused is null ? null : SyncVisibleText.Of(input.MergeRefused, MaxTextShown),
            merge is null ? SyncApplyMode.Replace : SyncApplyMode.Merge,
            input.Reinstate,
            import?.Notes.Select(note => new SyncPreviewNoteModel(note.Kind, SyncPreviewSession.Name(note.Name), SyncVisibleText.Of(note.Note, SyncSessionLimits.MaxNoteChars), note.Note.Length)).ToList() ?? [],
            import is null ? [] : TextOf(import),
            import is null || import.Urls.Count == 0 ? null : AddressesOf(import),
            input.Conflicts.Select(SyncCategories.Id).ToList(),
            input.Warnings.Concat(import?.Warnings ?? []).Concat(input.Merge?.Import.Warnings ?? []).Distinct(StringComparer.Ordinal).ToList());
    }

    private static SyncPreviewCategoryModel CategoryOf(SyncPreviewCategoryInputModel category)
    {
        var (changes, omitted) = SyncPreviewChanges.Between(category.Local, category.Received);
        return new SyncPreviewCategoryModel(SyncCategories.Id(category.Category), category.Version, changes, omitted);
    }

    private static SyncPreviewAddressesModel AddressesOf(SyncSessionImportModel import) =>
        new(import.Urls.Count, import.Urls.Values.Select(SyncUrlPolicy.HostOf).OfType<string>().Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToList());

    private static List<SyncPreviewTextModel> TextOf(SyncSessionImportModel import)
    {
        var shown = new List<SyncPreviewTextModel>();
        foreach (var workspace in import.Session.Workspaces)
        {
            for (var tabIndex = 0; tabIndex < workspace.Tabs.Count; tabIndex++)
            {
                var panes = SplitTree.Panes(workspace.Tabs[tabIndex].Tree).ToList();
                for (var paneIndex = 0; paneIndex < panes.Count; paneIndex++)
                {
                    if (import.Text.TryGetValue(panes[paneIndex].Id, out var text))
                    {
                        var label = $"{SyncPreviewSession.Name(workspace.Name)} / onglet {tabIndex + 1} / pane {paneIndex + 1}";
                        shown.Add(new SyncPreviewTextModel(label, SyncVisibleText.Of(LastLines(text), MaxTextShown), Encoding.UTF8.GetByteCount(text)));
                    }
                }
            }
        }

        return shown;
    }

    private static string LastLines(string text)
    {
        var lines = SelectGraphicRendition().Replace(text, string.Empty).Replace("\r\n", "\n", StringComparison.Ordinal).TrimEnd().Split('\n');
        return string.Join('\n', lines.Skip(Math.Max(0, lines.Length - TextLines)));
    }

    [GeneratedRegex(@"\x1b\[[0-9;:]*m")]
    private static partial Regex SelectGraphicRendition();
}
