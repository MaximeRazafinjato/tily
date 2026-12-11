namespace Tily.Core.Sync.Registry;

public sealed record SyncDataKeyModel(string Id, byte[] Key);

public sealed record SyncDataKeysModel(IReadOnlyList<SyncDataKeyModel> Keys)
{
    public const int MaxKeys = 64;

    public static readonly SyncDataKeysModel Empty = new([]);

    public byte[]? Find(string? id) => Keys.FirstOrDefault(key => string.Equals(key.Id, id, StringComparison.Ordinal))?.Key;
}
