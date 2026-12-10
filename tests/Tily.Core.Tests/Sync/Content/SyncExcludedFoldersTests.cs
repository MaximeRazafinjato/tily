using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncExcludedFoldersTests
{
    [Fact]
    public void ForThisPc_WhenCalled_ThenTemporaryFolderExcludedWithoutTrailingSeparator()
    {
        var temporary = Path.GetTempPath().TrimEnd('\\');

        Assert.Contains(temporary, SyncExcludedFolders.ForThisPc(), StringComparer.OrdinalIgnoreCase);
    }

    [Fact]
    public void ForThisPc_WhenCalled_ThenDownloadsExcluded()
    {
        var downloads = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");

        Assert.Contains(downloads, SyncExcludedFolders.ForThisPc(), StringComparer.OrdinalIgnoreCase);
    }
}
