using Tily.Core.Sync;
using Tily.Core.Sync.Store;

namespace Tily.Host.Bridge;

internal sealed class SyncStoreSlot : ISyncStore
{
    private ISyncStore? _current;

    public ISyncStore? Current
    {
        get => Volatile.Read(ref _current);
        set => Volatile.Write(ref _current, value);
    }

    public Task<IReadOnlyList<SyncRemoteFileModel>> ListAsync(CancellationToken token) => Require().ListAsync(token);

    public Task<byte[]?> ReadAsync(SyncRemoteFileModel file, long maxBytes, CancellationToken token) => Require().ReadAsync(file, maxBytes, token);

    public Task<SyncRemoteFileModel> CreateAsync(string name, byte[] content, CancellationToken token) => Require().CreateAsync(name, content, token);

    public Task DeleteAsync(string id, CancellationToken token) => Require().DeleteAsync(id, token);

    public Task DeleteAllAsync(CancellationToken token) => Require().DeleteAllAsync(token);

    private ISyncStore Require() => Current ?? throw new SyncException(SyncFeedMessages.NotConnected);
}
