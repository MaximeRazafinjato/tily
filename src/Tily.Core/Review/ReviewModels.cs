using System.Text.Json.Serialization;

namespace Tily.Core.Review;

[JsonConverter(typeof(JsonStringEnumConverter<ReviewScope>))]
public enum ReviewScope
{
    [JsonStringEnumMemberName("branch")] Branch,
    [JsonStringEnumMemberName("sinceReview")] SinceReview,
    [JsonStringEnumMemberName("uncommitted")] Uncommitted,
    [JsonStringEnumMemberName("turn")] Turn,
    [JsonStringEnumMemberName("mergeRequest")] MergeRequest
}

[JsonConverter(typeof(JsonStringEnumConverter<ReviewCommentStatus>))]
public enum ReviewCommentStatus
{
    [JsonStringEnumMemberName("draft")] Draft,
    [JsonStringEnumMemberName("sent")] Sent,
    [JsonStringEnumMemberName("resolved")] Resolved,
    [JsonStringEnumMemberName("suggested")] Suggested
}

[JsonConverter(typeof(JsonStringEnumConverter<ReviewCommentFate>))]
public enum ReviewCommentFate
{
    [JsonStringEnumMemberName("none")] None,
    [JsonStringEnumMemberName("answered")] Answered,
    [JsonStringEnumMemberName("untouched")] Untouched,
    [JsonStringEnumMemberName("changed")] Changed
}

public sealed record ReviewFileModel(string Path, string? OldPath, string Status, int Added, int Removed, bool Binary, string Blob, bool Seen);

public sealed record ReviewCommentModel(string Id, string Path, int Line, int EndLine, string Text, ReviewCommentStatus Status, DateTime CreatedAtUtc)
{
    public IReadOnlyList<string> Anchor { get; init; } = [];

    public DateTime? SentAtUtc { get; init; }

    public string? Reply { get; init; }

    public DateTime? RepliedAtUtc { get; init; }

    public ReviewCommentFate Fate { get; init; }
}

public sealed record ReviewStatusModel(int Files, int Seen, int Drafts, int Sent, int Suggestions);

public sealed record ReviewTurnRangeModel(string From, string To, string Label);

public sealed record ReviewSummaryModel(string Root, string? Branch, string BaseLabel, ReviewScope Scope, string From, string To, IReadOnlyList<ReviewFileModel> Files, DateTime? LastSentAtUtc)
{
    public IReadOnlyList<ReviewCommentModel> Comments { get; init; } = [];

    public ReviewMergeRequestModel? MergeRequest { get; init; }

    public bool OnTrees => Scope is ReviewScope.Turn or ReviewScope.MergeRequest;

    public int SeenCount => Files.Count(file => file.Seen);

    public int RemainingLines => Files.Where(file => !file.Seen).Sum(file => file.Added + file.Removed);

    public int DraftCount => Comments.Count(comment => comment.Status == ReviewCommentStatus.Draft);
}

public sealed record ReviewStateModel(string Root, string? Branch)
{
    public IReadOnlyDictionary<string, string> Seen { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public IReadOnlyList<ReviewCommentModel> Comments { get; init; } = [];

    public string? LastSentTree { get; init; }

    public DateTime? LastSentAtUtc { get; init; }
}

public sealed record ReviewPublicationModel(string Base, string Head, IReadOnlyList<string> Ids, IReadOnlyList<Tily.Core.Forge.ForgeReviewCommentModel> Comments);

public sealed record ReviewMessageModel(string Text, IReadOnlyList<string> Ids, string Tree);

public sealed class ReviewException(string message) : Exception(message);

public sealed record ReviewBaseModel(string Label, string Commit);
