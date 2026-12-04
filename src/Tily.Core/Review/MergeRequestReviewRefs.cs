using System.Globalization;
using Tily.Core.Git;

namespace Tily.Core.Review;

public sealed record ReviewMergeRequestModel(int Number, string Reference, string Title, string Author, string Source, string Target, string Url, string Kind);

public static class MergeRequestReviewRefs
{
    private const string RefPrefix = "refs/tily/revues/";
    private const string GitLabKind = "gitlab";
    private static readonly TimeSpan FetchTimeout = TimeSpan.FromMinutes(2);

    public static ReviewMergeRequestModel Require(ReviewMergeRequestModel? mergeRequest)
    {
        if (mergeRequest is null || mergeRequest.Number <= 0)
        {
            throw new ReviewException("MR à relire non précisée.");
        }

        if (string.IsNullOrWhiteSpace(mergeRequest.Target) || mergeRequest.Target.StartsWith('-') || mergeRequest.Target.Any(char.IsWhiteSpace) || mergeRequest.Target.Contains(':') || mergeRequest.Target.Contains(".."))
        {
            throw new ReviewException($"Branche cible invalide : « {mergeRequest.Target} ».");
        }

        return mergeRequest;
    }

    public static string StateKey(ReviewMergeRequestModel mergeRequest) => $"mr:{Number(mergeRequest)}";

    public static (string From, string To) Fetch(GitRepository repository, ReviewMergeRequestModel mergeRequest)
    {
        var number = Number(mergeRequest);
        var head = mergeRequest.Kind == GitLabKind ? $"refs/merge-requests/{number}/head" : $"refs/pull/{number}/head";
        var source = $"{RefPrefix}{number}/source";
        var target = $"{RefPrefix}{number}/cible";
        var fetched = repository.Run(new GitRunOptionsModel(NeutralLocale: true, Timeout: FetchTimeout), "fetch", "--no-tags", "--no-write-fetch-head", "origin", $"+{head}:{source}", $"+refs/heads/{mergeRequest.Target}:{target}");
        if (!fetched.Succeeded)
        {
            throw new GitCommandException($"Impossible de récupérer {mergeRequest.Reference} depuis origin.", fetched.Error);
        }

        var to = repository.RefValue(source) ?? throw new ReviewException($"{mergeRequest.Reference} introuvable après le fetch.");
        var targetSha = repository.RefValue(target) ?? throw new ReviewException($"Branche cible « {mergeRequest.Target} » introuvable après le fetch.");
        var from = repository.Run("merge-base", targetSha, to) is { Succeeded: true } mergeBase && mergeBase.Output.Trim().Length > 0 ? mergeBase.Output.Trim() : targetSha;
        return (from, to);
    }

    private static string Number(ReviewMergeRequestModel mergeRequest) => mergeRequest.Number.ToString(CultureInfo.InvariantCulture);
}
