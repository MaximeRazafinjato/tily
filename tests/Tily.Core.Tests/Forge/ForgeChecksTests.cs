using Tily.Core.Forge;
using Xunit;

namespace Tily.Core.Tests.Forge;

public sealed class ForgeChecksTests
{
    private const string GitHubChecks = """
        [{"name":"build","state":"SUCCESS","bucket":"pass","link":"https://github.com/equipe/rachel/actions/runs/11/job/101"},
         {"name":"e2e","state":"FAILURE","bucket":"fail","link":"https://github.com/equipe/rachel/actions/runs/11/job/102"},
         {"name":"vercel","state":"PENDING","bucket":"pending","link":"https://vercel.com/equipe/rachel"}]
        """;

    private static readonly ForgeRemoteModel GitHub = new(ForgeKind.GitHub, "github.com", "equipe/rachel", "https://github.com/equipe/rachel");
    private static readonly ForgeRemoteModel GitLab = new(ForgeKind.GitLab, "gitlab.com", "equipe/rachel", "https://gitlab.com/equipe/rachel");

    [Fact]
    public void List_WhenGitHubChecksFailExitCode_ThenStillReadsThemAndFailureWins()
    {
        var runner = new FakeForgeRunner(_ => new ForgeOutputModel(1, GitHubChecks, string.Empty));

        var checks = new ForgeChecks(runner).List(GitHub, ".", 58);

        var summary = string.Join(",", checks.Checks.Select(check => $"{check.Name}:{check.State}:{check.Job}"));
        Assert.Equal((ForgeCheckState.Failure, "build:Success:101,e2e:Failure:102,vercel:Pending:", "pr checks 58 --repo github.com/equipe/rachel --json name,state,bucket,link"), (checks.Overall, summary, string.Join(" ", runner.Calls.Single().Arguments)));
    }

    [Fact]
    public void List_WhenGitHubReportsNoChecks_ThenEmptyWithoutOverall()
    {
        var runner = new FakeForgeRunner(_ => new ForgeOutputModel(1, string.Empty, "no checks reported on the 'feat/x' branch"));

        var checks = new ForgeChecks(runner).List(GitHub, ".", 58);

        Assert.Equal((0, (ForgeCheckState?)null), (checks.Checks.Count, checks.Overall));
    }

    [Fact]
    public void List_WhenGitLabPipelineRunning_ThenJobsOfLatestPipelineAndAllowedFailureSkipped()
    {
        var runner = new FakeForgeRunner(arguments => new ForgeOutputModel(0, arguments[1].Contains("/merge_requests/") ? """[{"id":77}]""" : """
            [{"id":5,"name":"lint","status":"success","web_url":"u5"},{"id":6,"name":"e2e","status":"running","web_url":"u6"},{"id":7,"name":"audit","status":"failed","allow_failure":true,"web_url":"u7"}]
            """, string.Empty));

        var checks = new ForgeChecks(runner).List(GitLab, ".", 12);

        var summary = string.Join(",", checks.Checks.Select(check => $"{check.Name}:{check.State}:{check.Job}"));
        Assert.Equal((ForgeCheckState.Pending, "lint:Success:5,e2e:Pending:6,audit:Skipped:7", "projects/equipe%2Frachel/pipelines/77/jobs?per_page=100"), (checks.Overall, summary, runner.Calls[1].Arguments[1]));
    }

    [Fact]
    public void List_WhenGitLabIdsBeyondInt32_ThenReadAsLong()
    {
        var runner = new FakeForgeRunner(arguments => new ForgeOutputModel(0, arguments[1].Contains("/merge_requests/") ? """[{"id":3000000000}]""" : """[{"id":9000000001,"name":"e2e","status":"failed","web_url":"u"}]""", string.Empty));

        var checks = new ForgeChecks(runner).List(GitLab, ".", 12);

        Assert.Equal(("projects/equipe%2Frachel/pipelines/3000000000/jobs?per_page=100", "9000000001"), (runner.Calls[1].Arguments[1], checks.Checks.Single().Job));
    }

    [Fact]
    public void Log_WhenGitLabTrace_ThenColorsAndSectionsRemovedAndTailKept()
    {
        var trace = "\u001b[0Ksection_start:1690000000:step_script\r\u001b[0K" + string.Join("\n", Enumerable.Range(1, 250).Select(line => $"\u001b[31mligne {line}\u001b[0m")) + "\n";
        var runner = FakeForgeRunner.Answering(trace);

        var log = new ForgeChecks(runner).Log(GitLab, ".", "6", "e2e", "u6").Log;

        Assert.Equal((200, "ligne 51", "ligne 250", false), (log.Split('\n').Length, log.Split('\n')[0], log.Split('\n')[^1], log.Contains('\u001b') || log.Contains("section_start")));
    }

    [Fact]
    public void Log_WhenNoJobId_ThenNoCallAndFrenchHint()
    {
        var runner = FakeForgeRunner.Answering("[]");

        var log = new ForgeChecks(runner).Log(GitHub, ".", "--web", "vercel", "https://vercel.com/equipe/rachel");

        Assert.Equal((0, true), (runner.Calls.Count, log.Log.StartsWith("Pas de journal")));
    }
}
