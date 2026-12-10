namespace Tily.Core.Sync.Local;

public sealed record SyncAcceptedModel(long Version, string Fingerprint, string Blob, string Emitter, DateTimeOffset At)
{
    public const long MaxVersion = (1L << 53) - 1;

    public static bool IsValidVersion(long version) => version is >= 1 and <= MaxVersion;

    public bool IsValid() =>
        IsValidVersion(Version)
        && SyncHex.IsValid(Fingerprint, SyncHex.HashLength)
        && SyncHex.IsValid(Blob, SyncHex.HashLength)
        && SyncHex.IsValid(Emitter, SyncHex.IdLength);
}
