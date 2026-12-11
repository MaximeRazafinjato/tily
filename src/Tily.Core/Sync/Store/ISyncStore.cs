namespace Tily.Core.Sync.Store;

public interface ISyncStore
{
    Task<IReadOnlyList<SyncRemoteFileModel>> ListAsync(CancellationToken token);

    Task<byte[]?> ReadAsync(SyncRemoteFileModel file, long maxBytes, CancellationToken token);

    Task<SyncRemoteFileModel> CreateAsync(string name, byte[] content, CancellationToken token);

    Task DeleteAsync(string id, CancellationToken token);

    Task DeleteAllAsync(CancellationToken token);
}
