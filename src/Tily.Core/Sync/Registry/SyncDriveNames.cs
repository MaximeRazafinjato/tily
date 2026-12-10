using System.Security.Cryptography;
using System.Text;
using Tily.Core.Sync.Crypto;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Registry;

public static class SyncDriveNames
{
    private static readonly IReadOnlyDictionary<string, int> RegistrySequences =
        Enumerable.Range(0, SyncRegistryChain.MaxEntries).ToDictionary(Registry, sequence => sequence, StringComparer.Ordinal);

    public static string Registry(int sequence) => NameOf($"tily-sync/registre/v1/{sequence}");

    public static string Keyring(string headHash) => NameOf($"tily-sync/trousseau/v1/{headHash}");

    public static IReadOnlyList<(int Sequence, SyncRemoteFileModel File)> Registries(IReadOnlyList<SyncRemoteFileModel> listing) =>
        listing
            .Where(file => RegistrySequences.ContainsKey(file.Name))
            .Select(file => (Sequence: RegistrySequences[file.Name], File: file))
            .OrderByDescending(registry => registry.Sequence)
            .ToList();

    private static string NameOf(string role) => SyncHex.IdOf(SHA256.HashData(Encoding.UTF8.GetBytes(role)));
}
