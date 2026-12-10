using Tily.Core.Sync.Google;
using Xunit;

namespace Tily.Core.Tests.Sync.Google;

public sealed class GoogleHttpTests
{
    [Fact]
    public void Create_WhenVersionKnown_ThenSendsTilyUserAgentAndLeavesDeadlinesToEachOperation()
    {
        using var http = GoogleHttp.Create("2.9.0-beta.1");

        Assert.Equal(("Tily/2.9.0-beta.1", Timeout.InfiniteTimeSpan), (http.DefaultRequestHeaders.UserAgent.ToString(), http.Timeout));
    }

    [Theory]
    [InlineData(0, 30)]
    [InlineData(1, 31)]
    [InlineData(65_536, 31)]
    [InlineData(16 * 1024 * 1024, 286)]
    public void UploadTimeout_WhenContentGrows_ThenAddsOneSecondPerSixtyFourKibibytes(long length, int expectedSeconds)
    {
        var timeout = GoogleHttp.UploadTimeout(GoogleHttp.RequestTimeout, length);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), timeout);
    }

    [Theory]
    [InlineData("")]
    [InlineData("version invalide")]
    public void Create_WhenVersionUnusable_ThenFallsBackToZeroVersion(string version)
    {
        using var http = GoogleHttp.Create(version);

        Assert.Equal("Tily/0.0.0", http.DefaultRequestHeaders.UserAgent.ToString());
    }

    [Theory]
    [InlineData("client.apps.googleusercontent.com", "", true)]
    [InlineData("", "secret", false)]
    [InlineData("   ", "secret", false)]
    public void IsConfigured_WhenClientIdGiven_ThenDependsOnClientIdOnly(string clientId, string secret, bool expected)
    {
        var client = new GoogleClientModel(clientId, secret);

        Assert.Equal(expected, client.IsConfigured);
    }
}
