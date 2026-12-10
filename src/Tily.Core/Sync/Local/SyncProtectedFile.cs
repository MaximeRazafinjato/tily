using System.Security.Cryptography;
using System.Text;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

public static class SyncProtectedFile
{
    public static void Write(string path, byte[] secret, string purpose)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        AtomicFile.Write(path, ProtectedData.Protect(secret, EntropyOf(purpose), DataProtectionScope.CurrentUser));
    }

    public static byte[]? Read(string path, string purpose)
    {
        try
        {
            return ProtectedData.Unprotect(File.ReadAllBytes(path), EntropyOf(purpose), DataProtectionScope.CurrentUser);
        }
        catch (Exception exception) when (exception is CryptographicException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static byte[] EntropyOf(string purpose) => Encoding.UTF8.GetBytes($"tily-sync/{purpose}/v1");
}
