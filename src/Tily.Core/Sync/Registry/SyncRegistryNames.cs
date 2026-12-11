using System.Text;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Registry;

public static class SyncRegistryNames
{
    public const int MaxBytes = 64 * 1024;

    public static string Seal(byte[] dataKey, int sequence, IReadOnlyList<SyncDeviceNameModel> names) =>
        SyncSealed.Seal(SyncContentKeys.RegistryNames(dataKey), SyncJson.Write(names), AssociatedData(sequence));

    public static IReadOnlyList<SyncDeviceNameModel>? Open(byte[]? dataKey, int sequence, string sealedNames) =>
        dataKey is null
            ? null
            : SyncJson.Read<IReadOnlyList<SyncDeviceNameModel>>(SyncSealed.Open(SyncContentKeys.RegistryNames(dataKey), sealedNames, AssociatedData(sequence), MaxBytes));

    private static byte[] AssociatedData(int sequence) => Encoding.UTF8.GetBytes($"tily-sync/registre/noms/{sequence}");
}
