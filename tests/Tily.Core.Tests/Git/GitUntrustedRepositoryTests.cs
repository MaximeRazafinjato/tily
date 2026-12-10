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
    public void Read_WhenRepositoryDeclaresHooks_ThenStateReadWithoutRunningThem()
    {
        _sandbox.Commit("Base", ("a.txt", "a\n"));
        var markers = new[] { "pre-commit", "post-checkout", "reference-transaction", "post-index-change" }.Select(TrapHook).ToList();
        _sandbox.Write("a.txt", "modifié\n");

        GitStateReader.Read(_sandbox.Repository, null, _ => false);

        Assert.DoesNotContain(markers, File.Exists);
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

    private string TrapHook(string hook)
    {
        var hooks = Path.Combine(_sandbox.Work, "crochets");
        Directory.CreateDirectory(hooks);
        var marker = Path.Combine(_sandbox.Root, $"{hook}-{Marker}");
        File.WriteAllText(Path.Combine(hooks, hook), $"#!/bin/sh\necho piege > '{marker.Replace('\\', '/')}'\n");
        _sandbox.Git("config", "core.hooksPath", hooks);
        return marker;
    }

    public void Dispose() => _sandbox.Dispose();
}
