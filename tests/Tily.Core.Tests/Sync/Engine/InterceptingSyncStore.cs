using Tily.Core.Sync.Store;

namespace Tily.Core.Tests.Sync.Engine;

internal sealed class InterceptingSyncStore(ISyncStore inner) : ISyncStore
{
    public Func<string, Task>? BeforeCreate { get; set; }

    public Task<IReadOnlyList<SyncRemoteFileModel>> ListAsync(CancellationToken token) => inner.ListAsync(token);

    public Task<byte[]?> ReadAsync(SyncRemoteFileModel file, long maxBytes, CancellationToken token) => inner.ReadAsync(file, maxBytes, token);

    public async Task<SyncRemoteFileModel> CreateAsync(string name, byte[] content, CancellationToken token)
    {
        if (BeforeCreate is { } intercept)
        {
            BeforeCreate = null;
            await intercept(name);
        }

        return await inner.CreateAsync(name, content, token);
    }

    public Task DeleteAsync(string id, CancellationToken token) => inner.DeleteAsync(id, token);

    public Task DeleteAllAsync(CancellationToken token) => inner.DeleteAllAsync(token);
}
