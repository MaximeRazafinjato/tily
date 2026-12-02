using Tily.Core.Captures;
using Tily.Core.Session;
using Xunit;

namespace Tily.Core.Tests.Captures;

public sealed class CaptureFilesTests : IDisposable
{
    private const string Name = "capture-20261202-005910-803.png";

    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-captures-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public void Read_WhenNameMatchesAndFileExists_ThenReturnsItsBytes()
    {
        Directory.CreateDirectory(Path.Combine(_data, CaptureFiles.FolderName));
        File.WriteAllBytes(Path.Combine(_data, CaptureFiles.FolderName, Name), [1, 2, 3]);

        var bytes = CaptureFiles.Read(_data, Name);

        Assert.Equal([1, 2, 3], bytes);
    }

    [Theory]
    [InlineData(@"..\session.json")]
    [InlineData(@"C:\Windows\win.ini")]
    [InlineData("capture-x.png")]
    [InlineData(null)]
    public void Read_WhenNameOutsidePattern_ThenRefusedInFrench(string? name)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => CaptureFiles.Read(_data, name));

        Assert.Equal("Nom de capture invalide.", exception.Message);
    }

    [Fact]
    public void Read_WhenFileGone_ThenFrenchMessage()
    {
        var exception = Assert.Throws<FileNotFoundException>(() => CaptureFiles.Read(_data, Name));

        Assert.Contains("n’existe plus", exception.Message);
    }

    [Fact]
    public void Validate_WhenTaskCaptures_ThenInvalidDroppedAndLastTwentyKept()
    {
        var session = SessionFactory.Initial();
        var valid = Enumerable.Range(0, 25).Select(index => new TaskCaptureModel { File = $"capture-20261202-0059{index:00}-000.png", Source = "le terminal" });
        var invalid = new TaskCaptureModel { File = @"..\session.json", Source = "piège" };
        session.Workspaces[0].Task = new TaskModel { Id = "t1", Title = "Tâche", Brief = string.Empty, Branch = "b", Repository = "r", Captures = [invalid, .. valid] };

        var result = SessionValidator.Validate(session);

        var kept = session.Workspaces[0].Task!.Captures;
        Assert.Equal((true, 20, "capture-20261202-005905-000.png"), (result.IsValid, kept.Count, kept[0].File));
    }

    public void Dispose()
    {
        if (Directory.Exists(_data))
        {
            Directory.Delete(_data, true);
        }
    }
}
