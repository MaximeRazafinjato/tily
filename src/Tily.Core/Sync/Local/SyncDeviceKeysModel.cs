namespace Tily.Core.Sync.Local;

public sealed record SyncStoredDataKeyModel(string Id, byte[] Key)
{
    public const int KeyLength = 32;

    public bool IsValid() => SyncHex.IsValid(Id, SyncHex.IdLength) && Key is { Length: KeyLength };
}

public sealed record SyncDeviceKeysModel(string DeviceId, byte[] SigningPrivate, byte[] ExchangePrivate, IReadOnlyList<SyncStoredDataKeyModel> DataKeys)
{
    public const int MaxDataKeys = 64;

    public byte[]? DataKey(string id) =>
        DataKeys.LastOrDefault(dataKey => string.Equals(dataKey.Id, id, StringComparison.OrdinalIgnoreCase))?.Key;

    public SyncDeviceKeysModel WithDataKey(string id, byte[] key) => this with
    {
        DataKeys = DataKeys
            .Where(dataKey => !string.Equals(dataKey.Id, id, StringComparison.OrdinalIgnoreCase))
            .Append(new SyncStoredDataKeyModel(id, key))
            .TakeLast(MaxDataKeys)
            .ToList()
    };

    public bool IsValid() =>
        SyncHex.IsValid(DeviceId, SyncHex.IdLength)
        && SigningPrivate is { Length: > 0 }
        && ExchangePrivate is { Length: > 0 }
        && DataKeys is { Count: <= MaxDataKeys }
        && DataKeys.All(dataKey => dataKey is not null && dataKey.IsValid())
        && DataKeys.Select(dataKey => dataKey.Id).Distinct(StringComparer.OrdinalIgnoreCase).Count() == DataKeys.Count;
}
