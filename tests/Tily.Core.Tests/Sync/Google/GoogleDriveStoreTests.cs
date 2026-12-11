using System.Net;
using Tily.Core.Sync;
using Tily.Core.Sync.Google;
using Tily.Core.Sync.Store;
using Xunit;

namespace Tily.Core.Tests.Sync.Google;

public sealed class GoogleDriveStoreTests
{
    private const string FirstName = "0123456789abcdef0123456789abcdef";
    private const string SecondName = "fedcba9876543210fedcba9876543210";

    private static readonly TimeSpan ShortTimeout = TimeSpan.FromMilliseconds(300);

    private static GoogleDriveStore StoreWith(RecordingHandler handler, Action? rejected = null) =>
        new(new HttpClient(handler), _ => Task.FromResult("acces-1"), rejected);

    private static GoogleDriveStore StoreWith(HttpMessageHandler handler, TimeSpan requestTimeout) =>
        new(new HttpClient(handler), _ => Task.FromResult("acces-1"), requestTimeout: requestTimeout);

    private static HttpResponseMessage Stalling() =>
        new(HttpStatusCode.OK) { Content = new StreamContent(new StallingStream()) };

    [Fact]
    public async Task ListAsync_WhenPaginated_ThenReadsEveryPageInAppDataFolder()
    {
        var handler = new RecordingHandler(request => RecordingHandler.Json(HttpStatusCode.OK, request.Uri.Query.Contains("pageToken=page-2")
            ? $$"""{"files":[{"id":"id-2","name":"{{SecondName}}","size":"8192"}]}"""
            : $$"""{"nextPageToken":"page-2","files":[{"id":"id-1","name":"{{FirstName}}","size":"4096"}]}"""));

        var files = await StoreWith(handler).ListAsync(CancellationToken.None);

        Assert.Equal([new SyncRemoteFileModel("id-1", FirstName, 4096), new SyncRemoteFileModel("id-2", SecondName, 8192)], files);
        Assert.All(handler.Requests, request => Assert.Contains("spaces=appDataFolder", request.Uri.Query));
    }

    [Fact]
    public async Task ListAsync_WhenNamesOrIdsAreForeign_ThenIgnoresThem()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK,
            $$"""{"files":[{"id":"id-1","name":"config.json"},{"id":"../x","name":"{{FirstName}}"},{"id":"id-3","name":"{{FirstName.ToUpperInvariant()}}"},{"id":"id-4","name":"{{SecondName}}"}]}"""));

        var files = await StoreWith(handler).ListAsync(CancellationToken.None);

        Assert.Equal("id-4", Assert.Single(files).Id);
    }

    [Fact]
    public async Task ListAsync_WhenCalled_ThenSendsBearerToken()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, """{"files":[]}"""));

        await StoreWith(handler).ListAsync(CancellationToken.None);

        Assert.Equal("acces-1", Assert.Single(handler.Requests).Bearer);
    }

    [Theory]
    [InlineData(HttpStatusCode.Unauthorized, GoogleMessages.Unauthorized)]
    [InlineData(HttpStatusCode.Forbidden, GoogleMessages.Forbidden)]
    [InlineData(HttpStatusCode.NotFound, GoogleMessages.NotFound)]
    [InlineData(HttpStatusCode.TooManyRequests, GoogleMessages.TooManyRequests)]
    [InlineData(HttpStatusCode.ServiceUnavailable, GoogleMessages.ServerError)]
    [InlineData(HttpStatusCode.Conflict, GoogleMessages.Unexpected)]
    public async Task ListAsync_WhenGoogleRefuses_ThenFailsWithFixedMessage(HttpStatusCode status, string expected)
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(status, """{"error":{"message":"détail interne de Google"}}"""));

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler).ListAsync(CancellationToken.None));

        Assert.Equal(expected, exception.Message);
    }

    [Fact]
    public async Task ListAsync_WhenAccessTokenRejected_ThenRenewsItAndRetriesOnce()
    {
        var rejected = 0;
        var handler = new RecordingHandler(_ => rejected == 0
            ? new HttpResponseMessage(HttpStatusCode.Unauthorized)
            : RecordingHandler.Json(HttpStatusCode.OK, """{"files":[]}"""));

        var files = await StoreWith(handler, () => rejected++).ListAsync(CancellationToken.None);

        Assert.Empty(files);
        Assert.Equal((1, 2), (rejected, handler.Requests.Count));
    }

    [Fact]
    public async Task CreateAsync_WhenCalled_ThenUploadsMultipartIntoAppDataFolder()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, $$"""{"id":"nouvel-id","name":"{{FirstName}}"}"""));

        var file = await StoreWith(handler).CreateAsync(FirstName, [1, 2, 3], CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal(new SyncRemoteFileModel("nouvel-id", FirstName, 3), file);
        Assert.Equal((HttpMethod.Post, GoogleDriveStore.UploadEndpoint), (request.Method, request.Uri.GetLeftPart(UriPartial.Path)));
        Assert.Contains("uploadType=multipart", request.Uri.Query);
        Assert.StartsWith("multipart/related; boundary=", request.ContentType);
        Assert.Contains($$"""{"name":"{{FirstName}}","parents":["appDataFolder"]}""", request.Text);
    }

    [Fact]
    public async Task CreateAsync_WhenNameInvalid_ThenSendsNothing()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));

        await Assert.ThrowsAsync<ArgumentException>(() => StoreWith(handler).CreateAsync("config.json", [1], CancellationToken.None));

        Assert.Empty(handler.Requests);
    }

    [Fact]
    public async Task CreateAsync_WhenGoogleAnswersAnotherName_ThenRefuses()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, $$"""{"id":"nouvel-id","name":"{{SecondName}}"}"""));

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler).CreateAsync(FirstName, [1], CancellationToken.None));

        Assert.Equal(GoogleMessages.InvalidResponse, exception.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenContentLengthLies_ThenStopsAtMaxBytes()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Bytes(new byte[200_000], announcedLength: 10));

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler).ReadAsync(new SyncRemoteFileModel("id-1", FirstName, 10), 100_000, CancellationToken.None));

        Assert.Equal(SyncMessages.TooLarge, exception.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenWithinBound_ThenReturnsMediaContent()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Bytes([4, 5, 6]));

        var content = await StoreWith(handler).ReadAsync(new SyncRemoteFileModel("id-1", FirstName, 3), 3, CancellationToken.None);

        Assert.Equal([4, 5, 6], content);
        Assert.Equal(GoogleDriveStore.FilesEndpoint + "/id-1?alt=media", Assert.Single(handler.Requests).Uri.AbsoluteUri);
    }

    [Fact]
    public async Task ReadAsync_WhenFileGone_ThenReturnsNull()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        var content = await StoreWith(handler).ReadAsync(new SyncRemoteFileModel("id-1", FirstName, 3), 3, CancellationToken.None);

        Assert.Null(content);
    }

    [Fact]
    public async Task DeleteAsync_WhenFileGone_ThenSucceeds()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound));

        await StoreWith(handler).DeleteAsync("id-1", CancellationToken.None);

        Assert.Equal(HttpMethod.Delete, Assert.Single(handler.Requests).Method);
    }

    [Fact]
    public async Task DeleteAllAsync_WhenForeignNamesPresent_ThenDeletesEveryFile()
    {
        var handler = new RecordingHandler(request => request.Method == HttpMethod.Get
            ? RecordingHandler.Json(HttpStatusCode.OK, $$"""{"files":[{"id":"id-1","name":"config.json"},{"id":"id-2","name":"{{FirstName}}"}]}""")
            : new HttpResponseMessage(HttpStatusCode.NoContent));

        await StoreWith(handler).DeleteAllAsync(CancellationToken.None);

        Assert.Equal(["id-1", "id-2"], handler.Requests.Where(request => request.Method == HttpMethod.Delete).Select(request => request.Uri.Segments[^1]));
    }

    [Fact]
    public async Task Requests_WhenAnyOperationRuns_ThenNeverPatchesAFile()
    {
        var handler = new RecordingHandler(request => request.Method == HttpMethod.Post
            ? RecordingHandler.Json(HttpStatusCode.OK, $$"""{"id":"id-9","name":"{{FirstName}}"}""")
            : RecordingHandler.Json(HttpStatusCode.OK, $$"""{"files":[{"id":"id-1","name":"{{FirstName}}"}]}"""));
        var store = StoreWith(handler);

        await store.CreateAsync(FirstName, [1], CancellationToken.None);
        await store.DeleteAllAsync(CancellationToken.None);

        Assert.DoesNotContain(handler.Requests, request => request.Method == HttpMethod.Patch || request.Method == HttpMethod.Put);
    }

    [Fact]
    public async Task AccountAsync_WhenUserKnown_ThenReturnsEmailAndName()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, """{"user":{"emailAddress":"marie@example.com","displayName":"Marie\u202E"}}"""));

        var account = await StoreWith(handler).AccountAsync(CancellationToken.None);

        Assert.Equal(new GoogleAccountModel("marie@example.com", "Marie"), account);
        Assert.Contains("fields=user%28emailAddress%2CdisplayName%29", Assert.Single(handler.Requests).Uri.Query);
    }

    [Fact]
    public async Task AccountAsync_WhenAboutForbidden_ThenReturnsNull()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Forbidden));

        var account = await StoreWith(handler).AccountAsync(CancellationToken.None);

        Assert.Null(account);
    }

    [Fact]
    public async Task ListAsync_WhenAccessTokenRejectedTwice_ThenFailsWithoutAnotherRetry()
    {
        var rejected = 0;
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.Unauthorized));

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler, () => rejected++).ListAsync(CancellationToken.None));

        Assert.Equal((GoogleMessages.Unauthorized, 1, 2), (exception.Message, rejected, handler.Requests.Count));
    }

    [Fact]
    public async Task ListAsync_WhenPageTokenNeverEnds_ThenRefusesAfterMaxPages()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, """{"nextPageToken":"encore","files":[]}"""));

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler).ListAsync(CancellationToken.None));

        Assert.Equal((GoogleMessages.InvalidResponse, 100), (exception.Message, handler.Requests.Count));
    }

    [Fact]
    public async Task ListAsync_WhenBodyStalls_ThenFailsWithNoResponse()
    {
        var handler = new DelayingHandler(TimeSpan.Zero, Stalling);

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler, ShortTimeout).ListAsync(CancellationToken.None));

        Assert.Equal(GoogleMessages.NoResponse, exception.Message);
    }

    [Fact]
    public async Task CreateAsync_WhenUploadStalls_ThenFailsWithNoResponse()
    {
        var handler = new DelayingHandler(Timeout.InfiniteTimeSpan, () => new HttpResponseMessage(HttpStatusCode.OK));

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler, ShortTimeout).CreateAsync(FirstName, [1], CancellationToken.None));

        Assert.Equal(GoogleMessages.NoResponse, exception.Message);
    }

    [Fact]
    public async Task CreateAsync_WhenLargeUploadOutlastsRequestTimeout_ThenGetsTimeProportionalToItsSize()
    {
        var handler = new DelayingHandler(TimeSpan.FromSeconds(1), () => RecordingHandler.Json(HttpStatusCode.OK, $$"""{"id":"nouvel-id","name":"{{FirstName}}"}"""));

        var file = await StoreWith(handler, ShortTimeout).CreateAsync(FirstName, new byte[256 * 1024], CancellationToken.None);

        Assert.Equal("nouvel-id", file.Id);
    }

    [Fact]
    public async Task CreateAsync_WhenCallerCancels_ThenPropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var handler = new DelayingHandler(Timeout.InfiniteTimeSpan, () => new HttpResponseMessage(HttpStatusCode.OK));

        var exception = await Record.ExceptionAsync(() => StoreWith(handler, TimeSpan.FromMinutes(1)).CreateAsync(FirstName, [1], cancellation.Token));

        Assert.IsAssignableFrom<OperationCanceledException>(exception);
    }

    [Fact]
    public async Task ReadAsync_WhenMediaStreamStalls_ThenFailsWithNoResponse()
    {
        var handler = new DelayingHandler(TimeSpan.Zero, Stalling);

        var exception = await Assert.ThrowsAsync<SyncException>(() => StoreWith(handler, ShortTimeout).ReadAsync(new SyncRemoteFileModel("id-1", FirstName, 3), 3, CancellationToken.None));

        Assert.Equal(GoogleMessages.NoResponse, exception.Message);
    }

    [Fact]
    public async Task ReadAsync_WhenCallerCancelsStalledStream_ThenPropagatesCancellation()
    {
        using var cancellation = new CancellationTokenSource(TimeSpan.FromMilliseconds(100));
        var handler = new DelayingHandler(TimeSpan.Zero, Stalling);

        var exception = await Record.ExceptionAsync(() => StoreWith(handler, TimeSpan.FromMinutes(1)).ReadAsync(new SyncRemoteFileModel("id-1", FirstName, 3), 3, cancellation.Token));

        Assert.IsAssignableFrom<OperationCanceledException>(exception);
    }

    [Theory]
    [InlineData("")]
    [InlineData("../x")]
    [InlineData("id/autre")]
    [InlineData("id?alt=media")]
    public async Task ReadAndDelete_WhenFileIdInvalid_ThenSendNothing(string id)
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var store = StoreWith(handler);

        var content = await store.ReadAsync(new SyncRemoteFileModel(id, FirstName, 3), 3, CancellationToken.None);
        await store.DeleteAsync(id, CancellationToken.None);

        Assert.Equal((null, 0), (content, handler.Requests.Count));
    }

    [Fact]
    public async Task ReadAndDelete_WhenFileIdTooLong_ThenSendNothing()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var store = StoreWith(handler);
        var id = new string('a', 257);

        var content = await store.ReadAsync(new SyncRemoteFileModel(id, FirstName, 3), 3, CancellationToken.None);
        await store.DeleteAsync(id, CancellationToken.None);

        Assert.Equal((null, 0), (content, handler.Requests.Count));
    }

    [Fact]
    public async Task AccountAsync_WhenUserMissing_ThenReturnsNull()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, "{}"));

        var account = await StoreWith(handler).AccountAsync(CancellationToken.None);

        Assert.Null(account);
    }
}
