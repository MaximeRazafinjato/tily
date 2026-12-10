using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Crypto;

public static class SyncFingerprint
{
    private const int GroupLength = 4;
    private static readonly byte[] Prefix = Encoding.UTF8.GetBytes("tily-sync/empreinte/v1\0");

    public static string Of(byte[] signingPublic, byte[] exchangePublic)
    {
        var hash = SHA256.HashData([.. Prefix, .. SyncCanonical.Encode(signingPublic, exchangePublic)]);
        var hex = Convert.ToHexString(hash.AsSpan(0, SyncHex.IdBytes));
        return string.Join('-', hex.Chunk(GroupLength).Select(group => new string(group)));
    }
}
