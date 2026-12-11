using System.Net;
using System.Net.Http.Headers;
using System.Text.Json;

namespace Tily.Core.Sync.Google;

public static class GoogleHttp
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);

    private const int BufferSize = 81_920;
    private const double UploadBytesPerSecond = 64 * 1024;
    private const string ProductName = "Tily";
    private const string FallbackVersion = "0.0.0";

    public static HttpClient Create(string version)
    {
        var http = new HttpClient(new SocketsHttpHandler { AutomaticDecompression = DecompressionMethods.None, UseCookies = false })
        {
            Timeout = Timeout.InfiniteTimeSpan
        };
        http.DefaultRequestHeaders.UserAgent.Add(ProductOf(version));
        return http;
    }

    public static TimeSpan UploadTimeout(TimeSpan requestTimeout, long length) =>
        requestTimeout + TimeSpan.FromSeconds(Math.Ceiling(length / UploadBytesPerSecond));

    internal static async Task<HttpResponseMessage> SendAsync(HttpClient http, HttpRequestMessage request, TimeSpan timeout, CancellationToken token)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(timeout);
        try
        {
            return await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, deadline.Token);
        }
        catch (HttpRequestException)
        {
            throw new SyncException(GoogleMessages.Unreachable);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new SyncException(GoogleMessages.NoResponse);
        }
    }

    internal static async Task<byte[]> ReadAsync(HttpContent content, long maxBytes, string tooLargeMessage, TimeSpan idleTimeout, CancellationToken token)
    {
        using var idle = CancellationTokenSource.CreateLinkedTokenSource(token);
        try
        {
            idle.CancelAfter(idleTimeout);
            await using var stream = await content.ReadAsStreamAsync(idle.Token);
            using var received = new MemoryStream();
            var buffer = new byte[BufferSize];
            while (true)
            {
                idle.CancelAfter(idleTimeout);
                var read = await stream.ReadAsync(buffer, idle.Token);
                if (read == 0)
                {
                    return received.ToArray();
                }

                if (received.Length + read > maxBytes)
                {
                    throw new SyncException(tooLargeMessage);
                }

                received.Write(buffer, 0, read);
            }
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new SyncException(GoogleMessages.NoResponse);
        }
        catch (Exception exception) when (exception is IOException or HttpRequestException)
        {
            throw new SyncException(GoogleMessages.Unreachable);
        }
    }

    internal static string StatusMessage(HttpStatusCode status) => status switch
    {
        HttpStatusCode.Unauthorized => GoogleMessages.Unauthorized,
        HttpStatusCode.Forbidden => GoogleMessages.Forbidden,
        HttpStatusCode.NotFound => GoogleMessages.NotFound,
        HttpStatusCode.TooManyRequests => GoogleMessages.TooManyRequests,
        >= HttpStatusCode.InternalServerError => GoogleMessages.ServerError,
        _ => GoogleMessages.Unexpected
    };

    internal static JsonDocument ParseJson(byte[] body)
    {
        try
        {
            return JsonDocument.Parse(body);
        }
        catch (JsonException)
        {
            throw new SyncException(GoogleMessages.InvalidResponse);
        }
    }

    internal static string? StringOf(JsonElement element, string property) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;

    private static ProductInfoHeaderValue ProductOf(string version) =>
        ProductInfoHeaderValue.TryParse($"{ProductName}/{version}", out var product) && product.Product is not null
            ? product
            : new ProductInfoHeaderValue(ProductName, FallbackVersion);
}
