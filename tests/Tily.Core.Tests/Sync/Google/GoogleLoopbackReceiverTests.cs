using System.Net;
using System.Net.Sockets;
using System.Text;
using Tily.Core.Sync;
using Tily.Core.Sync.Google;
using Xunit;

namespace Tily.Core.Tests.Sync.Google;

public sealed class GoogleLoopbackReceiverTests : IDisposable
{
    private const string State = "etat-attendu";
    private readonly GoogleLoopbackReceiver _receiver = GoogleLoopbackReceiver.Start();

    public void Dispose() => _receiver.Dispose();

    private string Request(string target, string? host = null, string method = "GET") =>
        $"{method} {target} HTTP/1.1\r\nHost: {host ?? "127.0.0.1:" + _receiver.Port}\r\nUser-Agent: test\r\n\r\n";

    private Task<string> SendAsync(string request) => SendAsync(request, _receiver.Port);

    private static async Task<string> SendAsync(string request, int port)
    {
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, port);
        var stream = client.GetStream();
        await stream.WriteAsync(Encoding.ASCII.GetBytes(request));
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return await reader.ReadToEndAsync();
    }

    private static string StatusOf(string response) => response.Split("\r\n")[0];

    [Fact]
    public void Start_WhenCalled_ThenRedirectsToLoopbackAddressAndPort()
    {
        var redirect = _receiver.RedirectUri;

        Assert.Equal($"http://127.0.0.1:{_receiver.Port}", redirect);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenGoogleRedirects_ThenReturnsCodeWithFrenchPage()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var response = await SendAsync(Request($"/?state={State}&code=4%2Fcode-recu&scope=x"));

        Assert.Equal("4/code-recu", await receiving);
        Assert.Equal("HTTP/1.1 200 OK", StatusOf(response));
        Assert.Contains("Connexion à Google réussie", response);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenProbesArriveFirst_ThenIgnoresThemAndKeepsListening()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var favicon = await SendAsync(Request("/favicon.ico"));
        var wrongState = await SendAsync(Request("/?state=autre&code=piege"));
        var missingState = await SendAsync(Request("/?code=piege"));
        var duplicateState = await SendAsync(Request($"/?state={State}&state={State}&code=piege"));
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
        Assert.All([favicon, wrongState, missingState, duplicateState], response => Assert.Equal("HTTP/1.1 404 Not Found", StatusOf(response)));
    }

    [Theory]
    [InlineData("localhost")]
    [InlineData("127.0.0.1")]
    [InlineData("evil.example:80")]
    public async Task ReceiveCodeAsync_WhenHostDiffers_ThenAnswersBadRequestAndKeepsListening(string host)
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var refused = await SendAsync(Request($"/?state={State}&code=piege", host));
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
        Assert.Equal("HTTP/1.1 400 Bad Request", StatusOf(refused));
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenRequestTooLarge_ThenIgnoresItAndKeepsListening()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        await Record.ExceptionAsync(() => SendAsync($"GET /?state={State}&code=piege HTTP/1.1\r\nHost: 127.0.0.1:{_receiver.Port}\r\nX-Remplissage: {new string('a', 9000)}\r\n\r\n"));
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenUserRefuses_ThenThrowsGoogleRefused()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var response = await SendAsync(Request($"/?state={State}&error=access_denied"));

        var exception = await Assert.ThrowsAsync<SyncException>(() => receiving);
        Assert.Equal(SyncMessages.GoogleRefused, exception.Message);
        Assert.Contains("Connexion à Google refusée", response);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenCodeReceived_ThenStopsListening()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);
        await SendAsync(Request($"/?state={State}&code=bon"));
        await receiving;

        using var client = new TcpClient();
        var exception = await Record.ExceptionAsync(() => client.ConnectAsync(IPAddress.Loopback, _receiver.Port));

        Assert.IsType<SocketException>(exception);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenCancelled_ThenThrowsOperationCanceled()
    {
        using var cancellation = new CancellationTokenSource();
        var receiving = _receiver.ReceiveCodeAsync(State, cancellation.Token);

        await cancellation.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => receiving);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenReceiverDisposedMeanwhile_ThenThrowsOperationCanceled()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        _receiver.Dispose();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => receiving);
    }

    [Theory]
    [InlineData("POST")]
    [InlineData("OPTIONS")]
    public async Task ReceiveCodeAsync_WhenMethodIsNotGet_ThenAnswersBadRequestAndKeepsListening(string method)
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var refused = await SendAsync(Request($"/?state={State}&code=piege", method: method));
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
        Assert.Equal("HTTP/1.1 400 Bad Request", StatusOf(refused));
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenHostHeaderRepeated_ThenAnswersBadRequestAndKeepsListening()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var refused = await SendAsync($"GET /?state={State}&code=piege HTTP/1.1\r\nHost: evil.example\r\nHost: 127.0.0.1:{_receiver.Port}\r\n\r\n");
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
        Assert.Equal("HTTP/1.1 400 Bad Request", StatusOf(refused));
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenStateRightWithoutCodeNorError_ThenAnswersBadRequestAndKeepsListening()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var refused = await SendAsync(Request($"/?state={State}"));
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
        Assert.Equal("HTTP/1.1 400 Bad Request", StatusOf(refused));
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenPathIsNotRootDespiteRightState_ThenAnswersNotFoundAndKeepsListening()
    {
        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);

        var refused = await SendAsync(Request($"/rappel?state={State}&code=piege"));
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
        Assert.Equal("HTTP/1.1 404 Not Found", StatusOf(refused));
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenConnectionStaysMute_ThenDropsItAndReceivesTheRealCallback()
    {
        using var receiver = GoogleLoopbackReceiver.Start(TimeSpan.FromMinutes(1), TimeSpan.FromMilliseconds(300));
        using var mute = new TcpClient();
        await mute.ConnectAsync(IPAddress.Loopback, receiver.Port);
        var receiving = receiver.ReceiveCodeAsync(State, CancellationToken.None);

        await SendAsync($"GET /?state={State}&code=bon HTTP/1.1\r\nHost: 127.0.0.1:{receiver.Port}\r\n\r\n", receiver.Port);

        Assert.Equal("bon", await receiving);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenPendingConnectionReset_ThenKeepsListening()
    {
        using (var reset = new TcpClient())
        {
            reset.LingerState = new LingerOption(true, 0);
            await reset.ConnectAsync(IPAddress.Loopback, _receiver.Port);
        }

        var receiving = _receiver.ReceiveCodeAsync(State, CancellationToken.None);
        await SendAsync(Request($"/?state={State}&code=bon"));

        Assert.Equal("bon", await receiving);
    }

    [Fact]
    public async Task ReceiveCodeAsync_WhenNoCallbackBeforeDeadline_ThenThrowsConnectionExpired()
    {
        using var receiver = GoogleLoopbackReceiver.Start(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(10));

        var exception = await Assert.ThrowsAsync<SyncException>(() => receiver.ReceiveCodeAsync(State, CancellationToken.None));

        Assert.Equal(GoogleMessages.ConnectionExpired, exception.Message);
    }
}
