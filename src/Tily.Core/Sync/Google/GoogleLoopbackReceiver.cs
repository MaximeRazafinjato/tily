using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;

namespace Tily.Core.Sync.Google;

public sealed class GoogleLoopbackReceiver : IDisposable
{
    private const int MaxRequestBytes = 8 * 1024;
    private const string SuccessPage = "<!doctype html><html lang=\"fr\"><head><meta charset=\"utf-8\"><title>Tily</title></head><body><p>Connexion à Google réussie. Vous pouvez fermer cette page et revenir à Tily.</p></body></html>";
    private const string RefusedPage = "<!doctype html><html lang=\"fr\"><head><meta charset=\"utf-8\"><title>Tily</title></head><body><p>Connexion à Google refusée. Vous pouvez fermer cette page et revenir à Tily.</p></body></html>";
    private static readonly byte[] HeaderEnd = "\r\n\r\n"u8.ToArray();
    private static readonly TimeSpan DefaultTimeout = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan DefaultConnectionTimeout = TimeSpan.FromSeconds(10);

    private readonly TcpListener _listener;
    private readonly string _expectedHost;
    private readonly TimeSpan _timeout;
    private readonly TimeSpan _connectionTimeout;
    private int _disposed;

    private GoogleLoopbackReceiver(TcpListener listener, TimeSpan timeout, TimeSpan connectionTimeout)
    {
        _listener = listener;
        _timeout = timeout;
        _connectionTimeout = connectionTimeout;
        Port = ((IPEndPoint)listener.LocalEndpoint).Port;
        _expectedHost = $"127.0.0.1:{Port.ToString(CultureInfo.InvariantCulture)}";
        RedirectUri = "http://" + _expectedHost;
    }

    public int Port { get; }

    public string RedirectUri { get; }

    public static GoogleLoopbackReceiver Start() => Start(DefaultTimeout, DefaultConnectionTimeout);

    public static GoogleLoopbackReceiver Start(TimeSpan timeout, TimeSpan connectionTimeout)
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        return new GoogleLoopbackReceiver(listener, timeout, connectionTimeout);
    }

    public async Task<string> ReceiveCodeAsync(string expectedState, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(_timeout);
        try
        {
            while (true)
            {
                using var connection = await AcceptAsync(deadline.Token);
                if (connection is not null && await AnswerAsync(connection, expectedState, deadline.Token) is { } code)
                {
                    return code;
                }
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new SyncException(GoogleMessages.ConnectionExpired);
        }
        catch (Exception exception) when (exception is SocketException or ObjectDisposedException or InvalidOperationException && Volatile.Read(ref _disposed) == 1)
        {
            throw new OperationCanceledException(token);
        }
        catch (SocketException)
        {
            throw new SyncException(GoogleMessages.LoopbackFailed);
        }
        finally
        {
            Dispose();
        }
    }

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 0)
        {
            _listener.Stop();
        }
    }

    private async Task<TcpClient?> AcceptAsync(CancellationToken token)
    {
        try
        {
            return await _listener.AcceptTcpClientAsync(token);
        }
        catch (SocketException exception) when (exception.SocketErrorCode is SocketError.ConnectionReset or SocketError.ConnectionAborted && Volatile.Read(ref _disposed) == 0)
        {
            return null;
        }
    }

    private async Task<string?> AnswerAsync(TcpClient connection, string expectedState, CancellationToken token)
    {
        using var connectionDeadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        connectionDeadline.CancelAfter(_connectionTimeout);
        var stream = connection.GetStream();
        GoogleLoopbackRequestModel? request;
        try
        {
            request = GoogleLoopbackRequest.Parse(await ReadHeadAsync(stream, connectionDeadline.Token));
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            return null;
        }
        catch (IOException)
        {
            return null;
        }

        var outcome = Decide(request, expectedState);
        await WriteQuietlyAsync(stream, outcome.Status, outcome.Page, connectionDeadline.Token);
        return outcome.Refused ? throw new SyncException(SyncMessages.GoogleRefused) : outcome.Code;
    }

    private Outcome Decide(GoogleLoopbackRequestModel? request, string expectedState)
    {
        if (request is null || request.Method != "GET" || !string.Equals(request.Host, _expectedHost, StringComparison.Ordinal))
        {
            return new Outcome(HttpStatusCode.BadRequest, null, null, false);
        }

        if (request.Path != "/" || request.Query is not { } query || !query.TryGetValue("state", out var state) || !SameState(state, expectedState))
        {
            return new Outcome(HttpStatusCode.NotFound, null, null, false);
        }

        if (query.ContainsKey("error"))
        {
            return new Outcome(HttpStatusCode.OK, RefusedPage, null, true);
        }

        return query.TryGetValue("code", out var code) && code.Length > 0
            ? new Outcome(HttpStatusCode.OK, SuccessPage, code, false)
            : new Outcome(HttpStatusCode.BadRequest, null, null, false);
    }

    private static bool SameState(string received, string expected) =>
        CryptographicOperations.FixedTimeEquals(SHA256.HashData(Encoding.UTF8.GetBytes(received)), SHA256.HashData(Encoding.UTF8.GetBytes(expected)));

    private static async Task<byte[]?> ReadHeadAsync(NetworkStream stream, CancellationToken token)
    {
        var buffer = new byte[MaxRequestBytes + 1];
        var length = 0;
        while (length < buffer.Length)
        {
            var read = await stream.ReadAsync(buffer.AsMemory(length), token);
            if (read == 0)
            {
                return null;
            }

            length += read;
            var end = buffer.AsSpan(0, length).IndexOf(HeaderEnd);
            if (end >= 0)
            {
                return end + HeaderEnd.Length <= MaxRequestBytes ? buffer[..end] : null;
            }
        }

        return null;
    }

    private static async Task WriteQuietlyAsync(NetworkStream stream, HttpStatusCode status, string? page, CancellationToken token)
    {
        var body = Encoding.UTF8.GetBytes(page ?? string.Empty);
        var head = $"HTTP/1.1 {(int)status} {ReasonOf(status)}\r\n"
            + "Content-Type: text/html; charset=utf-8\r\n"
            + $"Content-Length: {body.Length.ToString(CultureInfo.InvariantCulture)}\r\n"
            + "Cache-Control: no-store\r\n"
            + "Referrer-Policy: no-referrer\r\n"
            + "X-Content-Type-Options: nosniff\r\n"
            + "Content-Security-Policy: default-src 'none'\r\n"
            + "Connection: close\r\n\r\n";
        try
        {
            await stream.WriteAsync(Encoding.ASCII.GetBytes(head), token);
            await stream.WriteAsync(body, token);
            await stream.FlushAsync(token);
        }
        catch (Exception exception) when (exception is IOException or OperationCanceledException)
        {
        }
    }

    private static string ReasonOf(HttpStatusCode status) => status switch
    {
        HttpStatusCode.OK => "OK",
        HttpStatusCode.NotFound => "Not Found",
        _ => "Bad Request"
    };

    private sealed record Outcome(HttpStatusCode Status, string? Page, string? Code, bool Refused);
}
