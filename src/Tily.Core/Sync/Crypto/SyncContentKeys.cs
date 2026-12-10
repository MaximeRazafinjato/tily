using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncContentKeys
{
    public const int KeyBytes = 32;

    public static byte[] For(byte[] dataKey, SyncCategory category) => Expand(dataKey, $"tily-sync/categorie/v1/{SyncCategories.Id(category)}");

    public static byte[] Naming(byte[] dataKey) => Expand(dataKey, "tily-sync/noms/v1");

    public static byte[] Proof(byte[] dataKey) => Expand(dataKey, "tily-sync/preuve/v1");

    public static byte[] RegistryNames(byte[] dataKey) => Expand(dataKey, "tily-sync/registre/noms/v1");

    public static string FileNameOf(byte[] dataKey, SyncCategory category) =>
        SyncHex.IdOf(HMACSHA256.HashData(Naming(dataKey), Encoding.UTF8.GetBytes($"categorie/{SyncCategories.Id(category)}")));

    private static byte[] Expand(byte[] dataKey, string info)
    {
        if (dataKey.Length != SyncKeys.DataKeyBytes)
        {
            throw new SyncException(SyncMessages.Undecryptable);
        }

        return HKDF.Expand(HashAlgorithmName.SHA256, dataKey, KeyBytes, Encoding.UTF8.GetBytes(info));
    }
}
