using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Session;

public sealed class AtomicFileTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    public AtomicFileTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void Write_WhenBytes_ThenFileHoldsExactlyThemWithoutTemporaryFile()
    {
        var path = Path.Combine(_directory, "secret.key");
        byte[] content = [0x00, 0xEF, 0xBB, 0xBF, 0xFF, 0x0A];

        AtomicFile.Write(path, content);

        Assert.Equal(content, File.ReadAllBytes(path));
        Assert.False(File.Exists(path + ".tmp"));
    }

    [Fact]
    public void Write_WhenFileExists_ThenReplacesItsContent()
    {
        var path = Path.Combine(_directory, "secret.key");
        AtomicFile.Write(path, [1, 2, 3, 4, 5, 6, 7, 8]);

        AtomicFile.Write(path, [9]);

        Assert.Equal([9], File.ReadAllBytes(path));
    }

    [Fact]
    public void Write_WhenText_ThenWritesUtf8WithoutBom()
    {
        var path = Path.Combine(_directory, "sync.json");

        AtomicFile.Write(path, "é");

        Assert.Equal([0xC3, 0xA9], File.ReadAllBytes(path));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
