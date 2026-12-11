using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Google;

public static class GooglePkce
{
    private const int RandomBytes = 32;

    public static GooglePkceModel New()
    {
        var verifier = Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes));
        return new GooglePkceModel(verifier, ChallengeOf(verifier), Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(RandomBytes)));
    }

    public static string ChallengeOf(string verifier) =>
        Base64Url.EncodeToString(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));
}
