using System.Text.Json.Serialization;

namespace Tily.Core.Review;

[JsonConverter(typeof(JsonStringEnumConverter<ReviewScope>))]
public enum ReviewScope
{
    [JsonStringEnumMemberName("branch")] Branch,
    [JsonStringEnumMemberName("sinceReview")] SinceReview,
    [JsonStringEnumMemberName("uncommitted")] Uncommitted
}

public sealed record ReviewFileModel(string Path, string? OldPath, string Status, int Added, int Removed, bool Binary, string Blob, bool Seen);

public sealed record ReviewSummaryModel(string Root, string? Branch, string BaseLabel, ReviewScope Scope, string From, string To, IReadOnlyList<ReviewFileModel> Files, DateTime? LastSentAtUtc)
{
    public int SeenCount => Files.Count(file => file.Seen);

    public int RemainingLines => Files.Where(file => !file.Seen).Sum(file => file.Added + file.Removed);
}

public sealed record ReviewStateModel(string Root, string? Branch)
{
    public IReadOnlyDictionary<string, string> Seen { get; init; } = new Dictionary<string, string>(StringComparer.Ordinal);

    public string? LastSentTree { get; init; }

    public DateTime? LastSentAtUtc { get; init; }
}

public sealed record ReviewBaseModel(string Label, string Commit);
