using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncExcludedFoldersTests
{
    private const string UserShellFoldersKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders";
    private const string DownloadsValueName = "{374DE290-123F-4565-9164-39C4925E467B}";

    [Fact]
    public void ForThisPc_WhenCalled_ThenTemporaryFolderExcludedWithoutTrailingSeparator()
    {
        var temporary = Path.GetTempPath().TrimEnd('\\');

        Assert.Contains(temporary, SyncExcludedFolders.ForThisPc(), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void KnownDownloads_WhenCalled_ThenMatchesUserShellFolder()
    {
        var expected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(RegisteredDownloads()));

        var known = SyncExcludedFolders.KnownDownloads();

        Assert.Equal(expected, Path.TrimEndingDirectorySeparator(known ?? string.Empty), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void ForThisPc_WhenDownloadsRedirected_ThenRedirectedFolderExcluded()
    {
        var redirected = @"D:\Telechargements\";

        var excluded = SyncExcludedFolders.ForThisPc(redirected);

        Assert.Contains(@"D:\Telechargements", excluded, StringComparer.OrdinalIgnoreCase);
    }

    private static string RegisteredDownloads()
    {
        using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(UserShellFoldersKey);
        return key?.GetValue(DownloadsValueName) as string
            ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
    }
}
