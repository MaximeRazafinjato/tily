namespace Tily.Core.Sync.Registry;

public sealed record SyncDeviceAddedModel(string Id, SyncJoinMethod? Method, DateTimeOffset At);

public sealed record SyncRegistryVerificationModel
{
    public SyncRegistryEntryModel? Head { get; init; }
    public string? HeadHash { get; init; }
    public IReadOnlyList<SyncRegistryEntryModel> Chain { get; init; } = [];
    public IReadOnlyList<SyncDeviceAddedModel> Added { get; init; } = [];
    public IReadOnlyList<string> Removed { get; init; } = [];
    public bool Rotated { get; init; }
    public bool ThisDeviceRemoved { get; init; }
    public bool Diverged { get; init; }
    public string? MissingDataKeyId { get; init; }
    public string? Error { get; init; }

    public bool IsValid => Error is null;

    public static SyncRegistryVerificationModel Failure(string error, bool diverged = false) => new() { Error = error, Diverged = diverged };

    public static SyncRegistryVerificationModel MissingKey(string dataKeyId) => new() { Error = SyncMessages.MissingDataKey, MissingDataKeyId = dataKeyId };
}
