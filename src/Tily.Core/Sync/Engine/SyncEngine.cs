using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Local;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Engine;

public sealed partial class SyncEngine(ISyncStore store, SyncKeyStore keys, SyncLocalRegistryStore registry, TimeProvider time)
{
    public const long MaxRegistryBytes = 4 * 1024 * 1024;
    public const long MaxKeyringBytes = 256 * 1024;
    public const long MaxPairingBytes = 16 * 1024;
    public const long BlobMargin = 4096;

    private static readonly SyncRegistryFileModel EmptyRegistry = new() { Format = SyncJson.CurrentFormat, Entries = [], Endorsements = [] };

    private SyncEngineStateModel? _state;

    public int PassphraseIterations { get; init; } = SyncSecrets.PassphraseIterations;

    public async Task<SyncRemoteStatusModel> InspectAsync(CancellationToken token)
    {
        _state = null;
        var listing = await store.ListAsync(token);
        var hasRemote = SyncDriveNames.Registries(listing).Count > 0;
        if (registry.Load() is null)
        {
            return new SyncRemoteStatusModel(hasRemote ? SyncRemoteStatus.Initialized : SyncRemoteStatus.Empty);
        }

        if (keys.Load() is null)
        {
            return new SyncRemoteStatusModel(SyncRemoteStatus.KeysLost);
        }

        try
        {
            var update = await RefreshRegistryAsync(token);
            return new SyncRemoteStatusModel(update.ThisDeviceRemoved ? SyncRemoteStatus.ThisRemoved : SyncRemoteStatus.Paired, update);
        }
        catch (SyncRemoteStateException exception)
        {
            return new SyncRemoteStatusModel(exception.Status);
        }
    }

    public async Task<string> ActivateAsync(string deviceName, CancellationToken token)
    {
        RequireDeviceName(deviceName);
        if (registry.Load() is not null || keys.Exists)
        {
            throw new SyncException(SyncEngineMessages.LocalStatePresent);
        }

        if (SyncDriveNames.Registries(await store.ListAsync(token)).Count > 0)
        {
            throw new SyncException(SyncEngineMessages.AlreadyInitialized);
        }

        var dataKey = SyncKeys.NewDataKey();
        var dataKeyId = SyncKeys.DataKeyIdOf(dataKey);
        var device = SyncEngineKeys.NewDevice(SyncKeys.NewId(), SyncDataKeysModel.Empty).WithDataKey(dataKeyId, dataKey);
        var recoveryKey = SyncSecrets.NewRecoveryKey();
        var recovery = SyncSecretPairsModel.FromSeed(SyncSecrets.RecoverySeed(recoveryKey), SyncSecrets.RecoveryPurpose);
        var now = time.GetUtcNow();
        var entry = new SyncRegistryEntryModel
        {
            Format = SyncJson.CurrentFormat,
            Sequence = 0,
            Previous = string.Empty,
            Kind = SyncEnums.Name(SyncRegistryKind.Genesis),
            Signer = device.DeviceId,
            At = now,
            DataKeyId = dataKeyId,
            Devices = [SyncEngineKeys.RecordOf(device)],
            Names = SyncRegistryNames.Seal(dataKey, 0, [NameOf(device.DeviceId, deviceName, now, null)]),
            Recovery = recovery.Public,
            Passphrase = null
        };
        var change = new SyncRegistryChangeModel(
            entry,
            device.SigningPrivate,
            null,
            dataKey,
            file => SyncRegistryChain.Endorse(file, SyncEndorsementKind.Recovery, 0, recovery.Signing.PrivateKey),
            device);
        await CommitAsync(null, _ => change, token);
        return recoveryKey;
    }

    public async Task ResetAsync(CancellationToken token)
    {
        await store.DeleteAllAsync(token);
        await ForgetAsync(token);
    }

    public Task ForgetAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        _state = null;
        _pairing = null;
        _joining = null;
        keys.Delete();
        registry.Delete();
        return Task.CompletedTask;
    }

    public string? GenesisHash() =>
        registry.Load() is { Entries: [var genesis, ..] } ? SyncRegistryChain.HashOf(genesis) : null;

    private async Task<IReadOnlyList<(SyncRemoteFileModel File, T Content)>> ReadNamedAsync<T>(IReadOnlyList<SyncRemoteFileModel> listing, string name, long maxBytes, CancellationToken token)
        where T : class
    {
        var contents = new List<(SyncRemoteFileModel File, T Content)>();
        foreach (var file in listing.Where(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal)))
        {
            if (await ReadAcceptedAsync(file, maxBytes, token) is { } bytes && Parsed<T>(bytes) is { } content)
            {
                contents.Add((file, content));
            }
        }

        return contents;
    }

    private async Task<byte[]?> ReadAcceptedAsync(SyncRemoteFileModel file, long maxBytes, CancellationToken token)
    {
        try
        {
            return await store.ReadAsync(file, maxBytes, token);
        }
        catch (SyncException exception) when (IsRefusal(exception))
        {
            return null;
        }
    }

    private static bool IsRefusal(SyncException exception) =>
        string.Equals(exception.Message, SyncMessages.TooLarge, StringComparison.Ordinal);

    private static T? Parsed<T>(byte[] bytes)
        where T : class
    {
        try
        {
            return SyncJson.Read<T>(bytes);
        }
        catch (SyncException)
        {
            return null;
        }
    }

    private Task<SyncRemoteFileModel> CreateJsonAsync<T>(string name, T value, CancellationToken token) =>
        store.CreateAsync(name, SyncPadding.PadJson(SyncJson.Write(value)), token);

    private async Task DeleteAllNamedAsync(string name, CancellationToken token)
    {
        foreach (var file in (await store.ListAsync(token)).Where(candidate => string.Equals(candidate.Name, name, StringComparison.Ordinal)))
        {
            await store.DeleteAsync(file.Id, token);
        }
    }

    private static void RequireDeviceName(string? name)
    {
        if (!SyncDeviceNames.IsValid(name))
        {
            throw new SyncException(SyncEngineMessages.InvalidDeviceName);
        }
    }

    private static void RequireUniqueName(IReadOnlyList<SyncDeviceNameModel> names, string name, string? except)
    {
        if (names.Any(candidate => candidate.Id != except && string.Equals(candidate.Name, name, StringComparison.OrdinalIgnoreCase)))
        {
            throw new SyncException(SyncMessages.DuplicateDeviceName);
        }
    }

    private static SyncDeviceNameModel NameOf(string id, string name, DateTimeOffset at, SyncJoinMethod? method) => new()
    {
        Id = id,
        Name = name,
        AddedAt = at,
        Method = method is { } known ? SyncEnums.Name(known) : null
    };
}
