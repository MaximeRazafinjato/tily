using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;

namespace Tily.Core.Tests.Sync.Engine;

internal sealed class SyncEngineTestPc
{
    public SyncEngineTestPc(string name, string directory, ISyncStore store, TimeProvider time)
    {
        Name = name;
        Directory = directory;
        Keys = new SyncKeyStore(directory);
        Registry = new SyncLocalRegistryStore(directory);
        Engine = new SyncEngine(store, Keys, Registry, time) { PassphraseIterations = SyncSecrets.MinPassphraseIterations };
    }

    public string Name { get; }
    public string Directory { get; }
    public SyncKeyStore Keys { get; }
    public SyncLocalRegistryStore Registry { get; }
    public SyncEngine Engine { get; }

    public string Id => Keys.Load()!.DeviceId;

    public SyncDeviceKeysModel DeviceKeys => Keys.Load()!;

    public SyncRegistryEntryModel Head()
    {
        var local = Registry.Load()!;
        return SyncJson.Read<SyncRegistryEntryModel>(Convert.FromBase64String(local.Entries[^1].Payload));
    }

    public byte[] CurrentDataKey() => DeviceKeys.DataKey(Head().DataKeyId)!;
}
