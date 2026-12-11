using System.Net;
using System.Text;

namespace Tily.Core.Tests.Sync.Google;

internal sealed record RecordedRequestModel(HttpMethod Method, Uri Uri, string? Bearer, string? ContentType, byte[] Body)
{
    public string Text => Encoding.UTF8.GetString(Body);
}

internal sealed class RecordingHandler(Func<RecordedRequestModel, HttpResponseMessage> answer) : HttpMessageHandler
{
    public List<RecordedRequestModel> Requests { get; } = [];

    public static HttpResponseMessage Json(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    public static HttpResponseMessage Bytes(byte[] content, long? announcedLength = null)
    {
        var body = new ByteArrayContent(content);
        body.Headers.ContentLength = announcedLength ?? content.Length;
        return new HttpResponseMessage(HttpStatusCode.OK) { Content = body };
    }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var body = request.Content is null ? [] : await request.Content.ReadAsByteArrayAsync(cancellationToken);
        var recorded = new RecordedRequestModel(request.Method, request.RequestUri!, request.Headers.Authorization?.Parameter, request.Content?.Headers.ContentType?.ToString(), body);
        Requests.Add(recorded);
        return answer(recorded);
    }
}
