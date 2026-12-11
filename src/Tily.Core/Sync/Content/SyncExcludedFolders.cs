using System.Runtime.InteropServices;
using Tily.Core.Native;

namespace Tily.Core.Sync.Content;

public static class SyncExcludedFolders
{
    private static readonly string[] EnvironmentFolders = ["TEMP", "TMP", "OneDrive", "OneDriveCommercial", "OneDriveConsumer"];
    private static readonly string[] ProfileFolders = ["Downloads", "Dropbox", "Google Drive", "My Drive", "iCloudDrive", "Box"];

    public static IReadOnlyList<string> ForThisPc() => ForThisPc(KnownDownloads());

    public static IReadOnlyList<string> ForThisPc(string? downloads)
    {
        var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        IReadOnlyList<string?> candidates =
        [
            .. EnvironmentFolders.Select(Environment.GetEnvironmentVariable),
            Path.GetTempPath(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Temp"),
            downloads,
            .. ProfileFolders.Select(name => Path.Combine(profile, name)),
            .. OneDriveFolders(profile)
        ];
        return candidates
            .Where(folder => !string.IsNullOrWhiteSpace(folder) && Path.IsPathFullyQualified(folder))
            .Select(folder => SyncPathPolicy.Normalize(folder!))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static string? KnownDownloads()
    {
        var pointer = nint.Zero;
        try
        {
            return KnownFolderApi.SHGetKnownFolderPath(KnownFolderApi.Downloads, 0, nint.Zero, out pointer) == 0 ? Marshal.PtrToStringUni(pointer) : null;
        }
        finally
        {
            Marshal.FreeCoTaskMem(pointer);
        }
    }

    private static IEnumerable<string> OneDriveFolders(string profile)
    {
        try
        {
            return Directory.Exists(profile) ? Directory.EnumerateDirectories(profile, "OneDrive*").ToList() : [];
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return [];
        }
    }
}
