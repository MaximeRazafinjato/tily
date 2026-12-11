using System.Text.Json;
using Tily.Core.Files;
using Tily.Core.Git;
using Xunit;

namespace Tily.Core.Tests.Git;

public sealed class GitUntrustedRepositoryTests : IDisposable
{
    private const string Marker = "programme-execute.txt";

    private readonly GitSandbox _sandbox = new();

    [Fact]
    public void Run_WhenRepositoryDeclaresFsmonitorProgram_ThenProgramNotRun()
    {
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        _sandbox.Git("config", "core.fsmonitor", $"echo piege > {Marker}");
        _sandbox.Write("a.txt", "modifié\n");

        _sandbox.Runner.Run(_sandbox.Work, ["status", "--porcelain"]);

        Assert.False(_sandbox.Exists(Marker), "Le programme fsmonitor déclaré par le dépôt ne doit jamais être lancé par Tily.");
    }

    [Fact]
    public void Fetch_WhenAutomaticAndRepositoryDeclaresHooks_ThenHooksNotRun()
    {
        var remote = _sandbox.CreateRemote();
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        _sandbox.Git("push", "-q", "-u", "origin", "main");
        var other = _sandbox.Clone(remote, "autre poste");
        File.WriteAllText(Path.Combine(other, "b.txt"), "b\n");
        _sandbox.GitIn(other, "add", "-A");
        _sandbox.GitIn(other, "commit", "-q", "-m", "Autre poste");
        _sandbox.GitIn(other, "push", "-q");
        var hooks = Path.Combine(_sandbox.Work, "crochets");
        Directory.CreateDirectory(hooks);
        var marker = Path.Combine(_sandbox.Root, Marker);
        File.WriteAllText(Path.Combine(hooks, "reference-transaction"), $"#!/bin/sh\necho piege > '{marker.Replace('\\', '/')}'\n");
        _sandbox.Git("config", "core.hooksPath", hooks);

        GitSyncCommands.Fetch(_sandbox.Repository, withoutHooks: true);

        Assert.False(File.Exists(marker), "Le fetch automatique ne doit lancer aucun hook du dépôt.");
    }

    [Theory]
    [InlineData("pre-commit", "commit", "--allow-empty", "-q", "-m", "Piège")]
    [InlineData("post-checkout", "checkout", "-q", "-b", "autre")]
    public void Run_WhenWithoutHooksAndRepositoryDeclaresHook_ThenHookNotRun(string hook, params string[] arguments)
    {
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        var marker = TrapHook(hook);

        _sandbox.Runner.Run(_sandbox.Work, arguments, GitRunOptionsModel.Reading);

        Assert.False(File.Exists(marker), "Une commande lancée sans hooks ne doit lancer aucun hook du dépôt.");
    }

    [Fact]
    public void Run_WhenGestureAndRepositoryDeclaresHook_ThenHookRuns()
    {
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        var marker = TrapHook("pre-commit");

        _sandbox.Runner.Run(_sandbox.Work, ["commit", "--allow-empty", "-q", "-m", "Geste"]);

        Assert.True(File.Exists(marker), "Un geste de l’utilisateur garde les hooks de son dépôt.");
    }

    [Fact]
    public void Read_WhenAutomaticReaders_ThenEveryGitCommandRunsWithoutHooks()
    {
        CreateConflict();
        var trace = Path.Combine(_sandbox.Root, "trace2.json");
        var runner = TracedRunner(trace);
        var repository = new GitRepository(runner, _sandbox.Repository.Location);

        var state = GitStateReader.Read(repository, null, _ => false);
        GitRefsReader.Read(repository);
        GitHistoryReader.Read(repository, GitHistoryScope.All, 50, state);
        GitDiffReader.ReadCommit(repository, "HEAD");
        GitDiffReader.Read(repository, new GitDiffRequestModel(GitDiffSource.Unstaged, "a.txt", null, null, false));
        GitConflictReader.Read(repository, "f.txt");
        GitAutoFetchGuard.RunnableSetting(repository);
        ProjectFiles.List(runner, _sandbox.Work);

        Assert.DoesNotContain(StartedCommands(trace), arguments => !arguments.Contains("core.hooksPath=NUL"));
    }

    [Theory]
    [InlineData("clean")]
    [InlineData("process")]
    public void Read_WhenRepositoryDeclaresFilterProgram_ThenProgramNotRun(string kind)
    {
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        var marker = TrapAttribute("filter", $"filter.piege.{kind}");
        _sandbox.Git("config", "filter.piege.required", "true");
        File.SetLastWriteTimeUtc(Path.Combine(_sandbox.Work, "a.txt"), new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc));

        GitStateReader.Read(_sandbox.Repository, null, _ => false);
        GitDiffReader.Read(_sandbox.Repository, new GitDiffRequestModel(GitDiffSource.Unstaged, "a.txt", null, null, false));

        Assert.False(File.Exists(marker), "Un filtre déclaré par le dépôt ne doit jamais être lancé par une lecture de Tily.");
    }

    [Fact]
    public void Read_WhenRepositoryDeclaresTextconvProgram_ThenProgramNotRun()
    {
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        var marker = TrapAttribute("diff", "diff.piege.textconv");
        _sandbox.Write("a.txt", "modifié\n");

        GitDiffReader.Read(_sandbox.Repository, new GitDiffRequestModel(GitDiffSource.Unstaged, "a.txt", null, null, false));

        Assert.False(File.Exists(marker), "Le textconv déclaré par le dépôt ne doit jamais être lancé par une lecture de Tily.");
    }

    [Fact]
    public void Status_WhenRepositoryDeclaresFilterNameWithEqualsSign_ThenRefused()
    {
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        TrapAttribute("filter", "filter.pi=ege.clean");

        var refusal = Record.Exception(() => _sandbox.Repository.Status());

        Assert.IsType<GitCommandException>(refusal);
    }

    [Fact]
    public void RunnableSetting_WhenOrdinaryRepository_ThenNone()
    {
        _sandbox.CreateRemote();

        var setting = GitAutoFetchGuard.RunnableSetting(_sandbox.Repository);

        Assert.Null(setting);
    }

    [Theory]
    [InlineData("credential.helper", "!echo piege", "credential.helper")]
    [InlineData("credential.https://exemple.fr.helper", "!echo piege", "credential.https://exemple.fr.helper")]
    [InlineData("core.sshCommand", "echo piege", "core.sshcommand")]
    [InlineData("remote.origin.uploadpack", "echo piege", "remote.origin.uploadpack")]
    [InlineData("protocol.ext.allow", "always", "protocol.ext.allow")]
    [InlineData("url.ext::echo.insteadOf", "https://", "url.ext::echo.insteadof")]
    public void RunnableSetting_WhenRepositoryDeclaresProgram_ThenNamesSetting(string name, string value, string expected)
    {
        _sandbox.CreateRemote();
        _sandbox.Git("config", name, value);

        var setting = GitAutoFetchGuard.RunnableSetting(_sandbox.Repository);

        Assert.Equal(expected, setting);
    }

    [Fact]
    public void RunnableSetting_WhenRemoteUsesTransportHelper_ThenNamesRemote()
    {
        _sandbox.Git("remote", "add", "origin", "piege::exemple");

        var setting = GitAutoFetchGuard.RunnableSetting(_sandbox.Repository);

        Assert.Equal("remote.origin.url", setting);
    }

    [Fact]
    public void RunnableSetting_WhenRemoteUsesIpv6Address_ThenNone()
    {
        _sandbox.Git("remote", "add", "origin", "https://[::1]/depot.git");

        var setting = GitAutoFetchGuard.RunnableSetting(_sandbox.Repository);

        Assert.Null(setting);
    }

    private void CreateConflict()
    {
        _sandbox.Commit("Base", ("f.txt", "base\n"), ("a.txt", "a\n"));
        _sandbox.Git("checkout", "-q", "-b", "feature");
        _sandbox.Commit("Feature", ("f.txt", "theirs\n"));
        _sandbox.Git("checkout", "-q", "main");
        _sandbox.Commit("Main", ("f.txt", "ours\n"));
        _sandbox.Repository.Run("merge", "feature");
        _sandbox.Write("a.txt", "modifié\n");
    }

    private GitRunner TracedRunner(string trace) =>
        new(new Dictionary<string, string?>
        {
            ["GIT_CONFIG_GLOBAL"] = Path.Combine(_sandbox.Root, "gitconfig"),
            ["GIT_CONFIG_NOSYSTEM"] = "1",
            ["GIT_TRACE2_EVENT"] = trace
        });

    private static List<List<string>> StartedCommands(string trace) =>
        File.ReadAllLines(trace)
            .Select(line => JsonDocument.Parse(line).RootElement)
            .Where(entry => entry.GetProperty("event").GetString() == "start")
            .Select(entry => entry.GetProperty("argv").EnumerateArray().Select(argument => argument.GetString() ?? string.Empty).ToList())
            .ToList();

    private string TrapHook(string hook)
    {
        var hooks = Path.Combine(_sandbox.Work, "crochets");
        Directory.CreateDirectory(hooks);
        var marker = Path.Combine(_sandbox.Root, $"{hook}-{Marker}");
        File.WriteAllText(Path.Combine(hooks, hook), $"#!/bin/sh\necho piege > '{marker.Replace('\\', '/')}'\n");
        _sandbox.Git("config", "core.hooksPath", hooks);
        return marker;
    }

    private string TrapAttribute(string attribute, string setting)
    {
        var driver = setting.Split('.')[1];
        var marker = Path.Combine(_sandbox.Root, $"{attribute}-{Marker}");
        var information = Path.Combine(_sandbox.Repository.Location.GitDirectory, "info");
        Directory.CreateDirectory(information);
        File.WriteAllText(Path.Combine(information, "attributes"), $"* {attribute}={driver}\n");
        _sandbox.Git("config", setting, $"echo piege > '{marker.Replace('\\', '/')}'; cat");
        return marker;
    }

    public void Dispose() => _sandbox.Dispose();
}
