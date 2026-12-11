namespace Tily.Core.Sync.Content;

public sealed record SyncPathDecisionModel(bool Accepted, string Path, string? Reason, string? Shown)
{
    public static SyncPathDecisionModel Accept(string path) => new(true, path, null, null);

    public static SyncPathDecisionModel Refuse(string home, string reason, string shown) => new(false, home, reason, shown);
}
