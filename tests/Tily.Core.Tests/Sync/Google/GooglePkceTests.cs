using System.Security.Cryptography;
using System.Text;
using Tily.Core.Sync.Google;
using Xunit;

namespace Tily.Core.Tests.Sync.Google;

public sealed class GooglePkceTests
{
    [Fact]
    public void New_WhenCalled_ThenVerifierIsUrlSafeAndLongEnough()
    {
        var pkce = GooglePkce.New();

        Assert.Matches("^[A-Za-z0-9_-]{43}$", pkce.Verifier);
    }

    [Fact]
    public void New_WhenCalled_ThenChallengeIsSha256OfVerifier()
    {
        var pkce = GooglePkce.New();

        var expected = Convert.ToBase64String(SHA256.HashData(Encoding.ASCII.GetBytes(pkce.Verifier))).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        Assert.Equal(expected, pkce.Challenge);
    }

    [Fact]
    public void New_WhenCalledTwice_ThenStatesDiffer()
    {
        var first = GooglePkce.New();

        var second = GooglePkce.New();

        Assert.NotEqual(first.State, second.State);
    }

    [Fact]
    public void ToString_WhenCalled_ThenNeverShowsVerifier()
    {
        var pkce = GooglePkce.New();

        var shown = pkce.ToString();

        Assert.DoesNotContain(pkce.Verifier, shown);
    }
}
