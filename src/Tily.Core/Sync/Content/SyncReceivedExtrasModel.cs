namespace Tily.Core.Sync.Content;

public sealed record SyncReceivedExtrasModel
{
    public static readonly SyncReceivedExtrasModel None = new();

    public long SessionVersion { get; init; }

    public SyncAddressesPayloadModel? Addresses { get; init; }

    public SyncNotesPayloadModel? Notes { get; init; }

    public SyncTextPayloadModel? Text { get; init; }

    public bool Validate { get; init; }
}
