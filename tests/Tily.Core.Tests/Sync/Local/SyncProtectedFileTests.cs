using System.Text;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncProtectedFileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_directory, "sync", "secret.key");

    [Fact]
    public void Read_WhenWrittenWithSamePurpose_ThenReturnsSecret()
    {
        var secret = Encoding.UTF8.GetBytes("secret-de-test-à-protéger");

        SyncProtectedFile.Write(FilePath, secret, "test");
        var read = SyncProtectedFile.Read(FilePath, "test");

        Assert.Equal(secret, read);
    }

    [Fact]
    public void Write_WhenSecretWritten_ThenFileNeverContainsIt()
    {
        var secret = Encoding.UTF8.GetBytes("secret-de-test-reconnaissable");

        SyncProtectedFile.Write(FilePath, secret, "test");

        Assert.DoesNotContain("secret-de-test-reconnaissable", Encoding.UTF8.GetString(File.ReadAllBytes(FilePath)));
    }

    [Fact]
    public void Read_WhenOtherPurpose_ThenNull()
    {
        SyncProtectedFile.Write(FilePath, [1, 2, 3], "device");

        var read = SyncProtectedFile.Read(FilePath, "token");

        Assert.Null(read);
    }

    [Fact]
    public void Read_WhenFileCorrupted_ThenNull()
    {
        SyncProtectedFile.Write(FilePath, [1, 2, 3], "test");
        var bytes = File.ReadAllBytes(FilePath);
        bytes[^1] ^= 0xFF;
        File.WriteAllBytes(FilePath, bytes);

        var read = SyncProtectedFile.Read(FilePath, "test");

        Assert.Null(read);
    }

    [Fact]
    public void Read_WhenFolderMissing_ThenNull()
    {
        var read = SyncProtectedFile.Read(Path.Combine(_directory, "absent", "secret.key"), "test");

        Assert.Null(read);
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
