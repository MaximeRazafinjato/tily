using Tily.Core.Session;
using Tily.Core.Settings;
using Xunit;

namespace Tily.Core.Tests.Settings;

public sealed class AgentLimitTests : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-agents-" + Guid.NewGuid().ToString("N"));

    [Theory]
    [InlineData(null, 3)]
    [InlineData(0, 1)]
    [InlineData(5, 5)]
    [InlineData(99, 10)]
    public void Clamp_WhenValue_ThenWithinOneAndTen(int? value, int expected)
    {
        Assert.Equal(expected, AgentLimit.Clamp(value));
    }

    [Fact]
    public void Save_WhenMaxAgentsChanged_ThenLoadKeepsItClamped()
    {
        var service = new SettingsService(_directory);
        var settings = service.Load();
        settings.MaxAgents = 42;

        service.Save(settings);

        Assert.Equal(10, new SettingsService(_directory).Load().MaxAgents);
    }

    [Fact]
    public void Load_WhenProjectsFileSetsMaxAgents_ThenReadsIt()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "projects.json"), "{\"root\":\"D:\\\\Projets\",\"maxAgents\":1}");

        var settings = new SettingsService(_directory).Load();

        Assert.Equal((@"D:\Projets", 1), (settings.ProjectsRoot, settings.MaxAgents));
    }

    [Fact]
    public void Validate_WhenTaskQueue_ThenIncompleteEntriesDropped()
    {
        var session = SessionFactory.Initial();
        session.TaskQueue = [
            new QueuedTaskModel { Id = "q1", Title = "Pagination", Brief = "Paginer.", Branch = "feat/pagination", Repository = @"D:\dépôts\client" },
            new QueuedTaskModel { Id = "q2", Title = " ", Brief = "Sans titre.", Branch = "feat/x", Repository = "r" },
            new QueuedTaskModel { Id = "q3", Title = "Sans dépôt", Brief = "x", Branch = "feat/y", Repository = "" }
        ];

        var result = SessionValidator.Validate(session);

        Assert.Equal((true, "q1"), (result.IsValid, string.Join(",", session.TaskQueue.Select(queued => queued.Id))));
    }

    public void Dispose()
    {
        if (Directory.Exists(_directory))
        {
            Directory.Delete(_directory, true);
        }
    }
}
