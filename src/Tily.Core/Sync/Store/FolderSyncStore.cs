using System.Security.Cryptography;
using Tily.Core.Session;

namespace Tily.Core.Sync.Store;

public sealed class FolderSyncStore : ISyncStore
{
    private const char Separator = '.';
    private const int BufferSize = 81_920;

    private readonly string _directory;

    public FolderSyncStore(string directory)
    {
        Directory.CreateDirectory(directory);
        _directory = directory;
    }

    public Task<IReadOnlyList<SyncRemoteFileModel>> ListAsync(CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        IReadOnlyList<SyncRemoteFileModel> files = Files().Select(entry => entry.File).ToList();
        return Task.FromResult(files);
    }

    public async Task<byte[]?> ReadAsync(SyncRemoteFileModel file, long maxBytes, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (PathOf(file.Id) is not { } path)
        {
            return null;
        }

        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete, BufferSize, FileOptions.Asynchronous | FileOptions.SequentialScan);
            return await ReadBoundedAsync(stream, maxBytes, token);
        }
        catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
        {
            return null;
        }
    }

    public Task<SyncRemoteFileModel> CreateAsync(string name, byte[] content, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (!SyncStoreNames.IsValid(name))
        {
            throw new ArgumentException("Nom de fichier de synchronisation invalide.", nameof(name));
        }

        var id = RandomNumberGenerator.GetHexString(SyncStoreNames.Length, true);
        AtomicFile.Write(Path.Combine(_directory, name + Separator + id), content);
        return Task.FromResult(new SyncRemoteFileModel(id, name, content.LongLength));
    }

    public Task DeleteAsync(string id, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        if (PathOf(id) is { } path)
        {
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    public Task DeleteAllAsync(CancellationToken token)
    {
        foreach (var (_, path) in Files().ToList())
        {
            token.ThrowIfCancellationRequested();
            File.Delete(path);
        }

        return Task.CompletedTask;
    }

    private string? PathOf(string? id) =>
        SyncStoreNames.IsValid(id) ? Files().Where(entry => entry.File.Id == id).Select(entry => entry.Path).FirstOrDefault() : null;

    private IEnumerable<(SyncRemoteFileModel File, string Path)> Files()
    {
        foreach (var file in new DirectoryInfo(_directory).EnumerateFiles())
        {
            var parts = file.Name.Split(Separator);
            if (parts.Length == 2 && SyncStoreNames.IsValid(parts[0]) && SyncStoreNames.IsValid(parts[1]))
            {
                yield return (new SyncRemoteFileModel(parts[1], parts[0], file.Length), file.FullName);
            }
        }
    }

    private static async Task<byte[]> ReadBoundedAsync(Stream stream, long maxBytes, CancellationToken token)
    {
        using var content = new MemoryStream();
        var buffer = new byte[BufferSize];
        int read;
        while ((read = await stream.ReadAsync(buffer, token)) > 0)
        {
            if (content.Length + read > maxBytes)
            {
                throw new SyncException(SyncMessages.TooLarge);
            }

            content.Write(buffer, 0, read);
        }

        return content.ToArray();
    }
}
