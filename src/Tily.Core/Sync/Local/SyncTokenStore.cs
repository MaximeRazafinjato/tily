using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Local;

public sealed class SyncTokenStore
{
    public const string FileName = "token.key";
    private const string Purpose = "token";

    public SyncTokenStore(string dataDirectory) => FilePath = SyncLocalDirectory.FileIn(dataDirectory, FileName);

    public string FilePath { get; }

    public string? Load()
    {
        var plain = SyncProtectedFile.Read(FilePath, Purpose);
        if (plain is null)
        {
            return null;
        }

        try
        {
            var token = new UTF8Encoding(false, true).GetString(plain);
            return token.Length == 0 ? null : token;
        }
        catch (DecoderFallbackException)
        {
            return null;
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public void Save(string refreshToken)
    {
        if (string.IsNullOrEmpty(refreshToken))
        {
            throw new ArgumentException("Jeton Google vide : rien n'a été enregistré.", nameof(refreshToken));
        }

        var plain = Encoding.UTF8.GetBytes(refreshToken);
        try
        {
            SyncProtectedFile.Write(FilePath, plain, Purpose);
        }
        finally
        {
            CryptographicOperations.ZeroMemory(plain);
        }
    }

    public void Delete()
    {
        if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }
}
