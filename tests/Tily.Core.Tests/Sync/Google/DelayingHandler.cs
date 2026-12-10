namespace Tily.Core.Tests.Sync.Google;

internal sealed class DelayingHandler(TimeSpan delay, Func<HttpResponseMessage> answer) : HttpMessageHandler
{
    public int Requests { get; private set; }

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        Requests++;
        await Task.Delay(delay, cancellationToken);
        return answer();
    }
}
