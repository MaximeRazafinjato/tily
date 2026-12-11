using Tily.Core.Settings;

namespace Tily.Core.Sync.Content;

public sealed record SyncPathContextModel(
    string Home,
    IReadOnlyList<string> Roots,
    IReadOnlyList<string> Approved,
    IReadOnlyList<string> Excluded,
    Func<string, bool> IsFixedDrive,
    Func<string, bool> Exists)
{
    public static SyncPathContextModel ForThisPc(SettingsModel settings, IReadOnlyList<string> approved)
    {
        var projectsRoots = settings.ProjectsRoots().Where(root => !string.IsNullOrWhiteSpace(root)).ToList();
        IReadOnlyList<string> roots =
        [
            .. projectsRoots,
            .. projectsRoots.Select(root => settings.Worktrees.FolderFor(root)),
            .. settings.WorktreeFolders.SelectMany(entry => new[] { entry.Project, entry.Folder })
        ];
        return new SyncPathContextModel(
            Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            roots.Where(root => !string.IsNullOrWhiteSpace(root)).ToList(),
            approved,
            SyncExcludedFolders.ForThisPc(),
            IsFixed,
            Directory.Exists);
    }

    private static bool IsFixed(string drive)
    {
        try
        {
            return new DriveInfo(drive).DriveType == DriveType.Fixed;
        }
        catch (Exception exception) when (exception is ArgumentException or IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
