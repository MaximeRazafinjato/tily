using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Registry;

namespace Tily.Core.Tests.Sync.Registry;

internal sealed class SyncTestDevice(string name)
{
    public string Id { get; } = SyncKeys.NewId();
    public string Name { get; } = name;
    public SyncKeyPairModel Signing { get; } = SyncKeys.NewSigning();
    public SyncKeyPairModel Exchange { get; } = SyncKeys.NewExchange();

    public SyncRegistryDeviceModel Public => new()
    {
        Id = Id,
        SigningKey = Convert.ToBase64String(Signing.PublicKey),
        ExchangeKey = Convert.ToBase64String(Exchange.PublicKey)
    };
}
