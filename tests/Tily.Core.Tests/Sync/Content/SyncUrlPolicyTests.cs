using Tily.Core.Sync.Content;
using Xunit;

namespace Tily.Core.Tests.Sync.Content;

public sealed class SyncUrlPolicyTests
{
    [Theory]
    [InlineData("https://example.com/docs?token=secret#part", "https://example.com/docs")]
    [InlineData("http://Docs.Example.COM:8080/a/b", "http://docs.example.com:8080/a/b")]
    [InlineData("https://example.com:443/", "https://example.com/")]
    [InlineData("https://example.com", "https://example.com/")]
    [InlineData("https://bücher.example/livre", "https://xn--bcher-kva.example/livre")]
    public void Reduce_WhenPublicHttpUrl_ThenSchemeHostPortAndPathOnly(string url, string expected)
    {
        Assert.Equal(expected, SyncUrlPolicy.Reduce(url));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("about:blank")]
    [InlineData("file://serveur/partage/x.html")]
    [InlineData("file:///C:/Users/x.html")]
    [InlineData("ftp://example.com/x")]
    [InlineData("javascript:alert(1)")]
    [InlineData("https://user:secret@example.com/")]
    [InlineData("https://127.0.0.1/")]
    [InlineData("http://192.168.1.10:8080/")]
    [InlineData("https://[::1]/")]
    [InlineData("https://localhost/")]
    [InlineData("https://localhost:5173/")]
    [InlineData("https://intranet/")]
    [InlineData("https://app.localhost/")]
    [InlineData("https://imprimante.local/")]
    [InlineData("https://service.internal/")]
    [InlineData("https://box.home.arpa/")]
    [InlineData("https://nas.lan/")]
    [InlineData("https://example.com./")]
    [InlineData("/relatif/chemin")]
    public void Reduce_WhenNotPublicHttpUrl_ThenRefused(string? url)
    {
        Assert.Null(SyncUrlPolicy.Reduce(url));
    }

    [Fact]
    public void Reduce_WhenLongerThanMax_ThenRefused()
    {
        var url = "https://example.com/" + new string('a', SyncUrlPolicy.MaxLength);

        Assert.Null(SyncUrlPolicy.Reduce(url));
    }

    [Theory]
    [InlineData("https://example.com/docs", "example.com")]
    [InlineData("http://example.com:8080/docs", "example.com:8080")]
    [InlineData(null, null)]
    [InlineData("pas une adresse", null)]
    public void HostOf_WhenReduced_ThenHostAndExplicitPort(string? reduced, string? expected)
    {
        Assert.Equal(expected, SyncUrlPolicy.HostOf(reduced));
    }
}
