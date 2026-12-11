using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Registry;
using Tily.Core.Sync.Store;
using Tily.Core.Tests.Sync.Local;

namespace Tily.Core.Tests.Sync.Engine;

internal sealed class SyncEngineNetwork : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);

    private readonly string _root = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"));

    public SyncEngineNetwork()
    {
        DriveDirectory = Path.Combine(_root, "drive");
        Drive = new FolderSyncStore(DriveDirectory);
    }

    public string DriveDirectory { get; }
    public FolderSyncStore Drive { get; }
    public ManualTimeProvider Time { get; } = new(Start);
    public CancellationToken Token => CancellationToken.None;

    public SyncEngineTestPc Pc(string name, ISyncStore? store = null) =>
        new(name, Path.Combine(_root, name + "-" + Guid.NewGuid().ToString("N")), store ?? Drive, Time);

    public SyncEngineTestPc Restarted(SyncEngineTestPc pc, ISyncStore? store = null) =>
        new(pc.Name, pc.Directory, store ?? Drive, Time);

    public async Task<(SyncEngineTestPc Pc, string RecoveryKey)> ActivatedAsync(string name)
    {
        var pc = Pc(name);
        var recoveryKey = await pc.Engine.ActivateAsync(name, Token);
        return (pc, recoveryKey);
    }

    public async Task<SyncEngineTestPc> PairedAsync(SyncEngineTestPc member, string name, IReadOnlyDictionary<SyncCategory, long>? heads = null)
    {
        var pc = Pc(name);
        var result = await PairAsync(member, pc, heads);
        return result is null ? throw new InvalidOperationException("Appairage non abouti.") : pc;
    }

    public async Task<SyncPairingResultModel?> PairAsync(SyncEngineTestPc member, SyncEngineTestPc joining, IReadOnlyDictionary<SyncCategory, long>? heads = null)
    {
        var session = member.Engine.StartPairing();
        var join = await joining.Engine.DepositAsync(session.Code, joining.Name, Token);
        var request = await member.Engine.PollDepositAsync(session, Token);
        await member.Engine.ConfirmPairingAsync(session, request!, true, heads ?? new Dictionary<SyncCategory, long>(), Token);
        return await joining.Engine.PollReplyAsync(join, Token);
    }

    public async Task<IReadOnlyList<SyncRemoteFileModel>> FilesAsync() => await Drive.ListAsync(Token);

    public async Task<SyncRemoteFileModel> FileNamedAsync(string name) => (await FilesAsync()).Single(file => file.Name == name);

    public async Task<SyncRegistryFileModel> RegistryAsync()
    {
        var registries = SyncDriveNames.Registries(await FilesAsync());
        return SyncJson.Read<SyncRegistryFileModel>((await Drive.ReadAsync(registries[0].File, SyncEngine.MaxRegistryBytes, Token))!);
    }

    public static byte[] Payload(string text) => System.Text.Encoding.UTF8.GetBytes(text);

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }
}
