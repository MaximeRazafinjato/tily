using Tily.Core.Team;
using Xunit;

namespace Tily.Core.Tests.Team;

public sealed class TeamConfigTests : IDisposable
{
    private readonly string _repository = Path.Combine(Path.GetTempPath(), "tily-equipe-" + Guid.NewGuid().ToString("N"), "dépôt");

    private void WriteConfig(string json)
    {
        Directory.CreateDirectory(Path.Combine(_repository, ".tily"));
        File.WriteAllText(TeamConfig.FileOf(_repository), json);
    }

    [Fact]
    public void Read_WhenNoFile_ThenDefaultsWithoutError()
    {
        var read = TeamConfig.Read(_repository);

        Assert.Equal((false, null, null), (read.Exists, read.Config.Tasks.Branch, read.Error));
    }

    [Fact]
    public void Read_WhenValidWithComments_ThenTasksAndWorktreesRead()
    {
        WriteConfig("""
            {
              // convention de l’équipe
              "tasks": { "branch": "feat/{issue}-{titre}", "base": "develop", "planFirst": true, "reviewers": ["camille", "alex", "camille"] },
              "worktrees": { "install": "pnpm install", "afterCreate": ["docker compose up -d db", "dotnet ef database update"] },
            }
            """);

        var config = TeamConfig.Read(_repository).Config;

        Assert.Equal(("feat/{issue}-{titre}", "develop", true, "camille,alex", 2), (config.Tasks.Branch, config.Tasks.Base, config.Tasks.PlanFirst, string.Join(",", config.Tasks.Reviewers), config.Worktrees.AfterCreate.Count));
    }

    [Fact]
    public void Read_WhenPatternOrBaseUnsafe_ThenDropped()
    {
        WriteConfig("""{ "tasks": { "branch": "feat/{inconnu}-{titre}", "base": "--upload-pack=x" } }""");

        var tasks = TeamConfig.Read(_repository).Config.Tasks;

        Assert.Equal((null, null), (tasks.Branch, tasks.Base));
    }

    [Fact]
    public void Read_WhenPatternWithoutTitle_ThenDropped()
    {
        WriteConfig("""{ "tasks": { "branch": "feat/{issue}" } }""");

        Assert.Null(TeamConfig.Read(_repository).Config.Tasks.Branch);
    }

    [Fact]
    public void Read_WhenStartupTabs_ThenCommandOrHttpAddressKept()
    {
        WriteConfig("""
            { "startup": { "tabs": [
              { "name": "Serveur", "command": "pnpm dev" },
              { "name": "Front", "url": "http://localhost:5173" },
              { "name": "Les deux", "command": "pnpm dev", "url": "http://localhost:5173" },
              { "name": "Fichier", "url": "file:///C:/secret" },
              { "name": "", "command": "pnpm test" }
            ] } }
            """);

        var tabs = TeamConfig.Read(_repository).Config.Startup.Tabs;

        Assert.Equal("Serveur:pnpm dev|Front:http://localhost:5173", string.Join("|", tabs.Select(tab => $"{tab.Name}:{tab.Command ?? tab.Url}")));
    }

    [Fact]
    public void Read_WhenUnreadable_ThenDefaultsAndFrenchError()
    {
        WriteConfig("{ illisible");

        var read = TeamConfig.Read(_repository);

        Assert.Equal((true, true), (read.Exists, read.Error!.StartsWith("Configuration d’équipe illisible", StringComparison.Ordinal)));
    }

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_repository)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }
}
