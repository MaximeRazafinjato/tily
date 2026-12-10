using System.Net;
using Tily.Core.Sync;
using Tily.Core.Sync.Google;
using Tily.Core.Tests.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Google;

public sealed class GoogleOAuthClientTests
{
    private const string RedirectUri = "http://127.0.0.1:49152";
    private const string Secret = "description secrète de Google";
    private static readonly GoogleClientModel Client = new("client-tily.apps.googleusercontent.com", "secret-client");
    private static readonly GooglePkceModel Pkce = new("verificateur", "defi", "etat-aleatoire");

    private static string Granted(string scope = GoogleOAuthClient.Scope, bool refresh = true) =>
        $$"""{"access_token":"acces-1","expires_in":3599,{{(refresh ? "\"refresh_token\":\"rafraichissement\"," : string.Empty)}}"scope":"{{scope}}","token_type":"Bearer"}""";

    private static Dictionary<string, string> FieldsOf(string form) =>
        form.Split('&').Select(pair => pair.Split('=')).ToDictionary(pair => Uri.UnescapeDataString(pair[0]), pair => Uri.UnescapeDataString(pair[1].Replace('+', ' ')));

    [Fact]
    public void AuthorizationUrl_WhenBuilt_ThenRequestsOnlyAppDataScopeWithPkce()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => new HttpResponseMessage())), Client);

        var url = new Uri(client.AuthorizationUrl(RedirectUri, Pkce));

        var query = FieldsOf(url.Query.TrimStart('?'));
        Assert.Equal(GoogleOAuthClient.AuthorizationEndpoint, url.GetLeftPart(UriPartial.Path));
        Assert.Equal(new Dictionary<string, string>
        {
            ["client_id"] = Client.ClientId,
            ["redirect_uri"] = RedirectUri,
            ["response_type"] = "code",
            ["scope"] = "https://www.googleapis.com/auth/drive.appdata",
            ["code_challenge"] = "defi",
            ["code_challenge_method"] = "S256",
            ["state"] = "etat-aleatoire",
            ["access_type"] = "offline",
            ["prompt"] = "consent"
        }, query);
    }

    [Fact]
    public async Task ExchangeAsync_WhenGoogleGrantsAppData_ThenSendsVerifierAndReturnsTokens()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, Granted()));
        var client = new GoogleOAuthClient(new HttpClient(handler), Client);

        var tokens = await client.ExchangeAsync("code-1", RedirectUri, "verificateur", CancellationToken.None);

        Assert.Equal(("acces-1", "rafraichissement"), (tokens.AccessToken, tokens.RefreshToken));
        Assert.Equal(new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = "code-1",
            ["redirect_uri"] = RedirectUri,
            ["code_verifier"] = "verificateur",
            ["client_id"] = Client.ClientId,
            ["client_secret"] = Client.ClientSecret
        }, FieldsOf(Assert.Single(handler.Requests).Text));
    }

    [Theory]
    [InlineData("https://www.googleapis.com/auth/drive.appdata https://www.googleapis.com/auth/drive")]
    [InlineData("https://www.googleapis.com/auth/drive.file")]
    [InlineData("")]
    public async Task ExchangeAsync_WhenScopeDiffers_ThenRevokesAndRefuses(string scope)
    {
        var handler = new RecordingHandler(request => request.Uri.AbsoluteUri == GoogleOAuthClient.TokenEndpoint
            ? RecordingHandler.Json(HttpStatusCode.OK, Granted(scope))
            : new HttpResponseMessage(HttpStatusCode.OK));
        var client = new GoogleOAuthClient(new HttpClient(handler), Client);

        var exception = await Assert.ThrowsAsync<SyncException>(() => client.ExchangeAsync("code-1", RedirectUri, "verificateur", CancellationToken.None));

        Assert.Equal(GoogleMessages.ScopeRefused, exception.Message);
        Assert.Equal(("token", "rafraichissement"), FieldsOf(handler.Requests[1].Text).Select(field => (field.Key, field.Value)).Single());
    }

    [Fact]
    public async Task ExchangeAsync_WhenRefreshTokenMissing_ThenRefuses()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, Granted(refresh: false)))), Client);

        var exception = await Assert.ThrowsAsync<SyncException>(() => client.ExchangeAsync("code-1", RedirectUri, "verificateur", CancellationToken.None));

        Assert.Equal(GoogleMessages.MissingRefreshToken, exception.Message);
    }

    [Fact]
    public async Task ExchangeAsync_WhenCodeRefused_ThenNeverRepeatsGoogleDescription()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.BadRequest, $$"""{"error":"invalid_grant","error_description":"{{Secret}}"}"""))), Client);

        var exception = await Assert.ThrowsAsync<SyncException>(() => client.ExchangeAsync("code-1", RedirectUri, "verificateur", CancellationToken.None));

        Assert.Equal(SyncMessages.GoogleRefused, exception.Message);
    }

    [Fact]
    public async Task AccessTokenAsync_WhenGrantRevoked_ThenThrowsAccessRevoked()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.BadRequest, $$"""{"error":"invalid_grant","error_description":"{{Secret}}"}"""))), Client);

        var exception = await Assert.ThrowsAsync<SyncAccessRevokedException>(() => client.AccessTokenAsync("rafraichissement", CancellationToken.None));

        Assert.Equal(SyncMessages.AccessRevoked, exception.Message);
    }

    [Fact]
    public async Task AccessTokenAsync_WhenClientRefused_ThenFailsWithFixedMessage()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.Unauthorized, $$"""{"error":"invalid_client","error_description":"{{Secret}}"}"""))), Client);

        var exception = await Assert.ThrowsAsync<SyncException>(() => client.AccessTokenAsync("rafraichissement", CancellationToken.None));

        Assert.Equal(GoogleMessages.ClientRefused, exception.Message);
    }

    [Fact]
    public async Task AccessTokenAsync_WhenNetworkFails_ThenNeverRepeatsExceptionMessage()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => throw new HttpRequestException(Secret))), Client);

        var exception = await Assert.ThrowsAsync<SyncException>(() => client.AccessTokenAsync("rafraichissement", CancellationToken.None));

        Assert.Equal(GoogleMessages.Unreachable, exception.Message);
    }

    [Fact]
    public async Task AccessTokenAsync_WhenRecentTokenKnown_ThenReusesItUntilOneMinuteBeforeExpiry()
    {
        var time = new ManualTimeProvider(new DateTimeOffset(2026, 12, 10, 9, 0, 0, TimeSpan.Zero));
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, Granted()));
        var client = new GoogleOAuthClient(new HttpClient(handler), Client, time);
        await client.ExchangeAsync("code-1", RedirectUri, "verificateur", CancellationToken.None);
        await client.AccessTokenAsync("rafraichissement", CancellationToken.None);

        time.Advance(TimeSpan.FromSeconds(3599 - 59));
        await client.AccessTokenAsync("rafraichissement", CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
        Assert.Equal("refresh_token", FieldsOf(handler.Requests[1].Text)["grant_type"]);
    }

    [Fact]
    public async Task AccessTokenAsync_WhenTokenForgotten_ThenAsksGoogleAgain()
    {
        var handler = new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.OK, Granted()));
        var client = new GoogleOAuthClient(new HttpClient(handler), Client);
        await client.AccessTokenAsync("rafraichissement", CancellationToken.None);

        client.ForgetAccessToken();
        await client.AccessTokenAsync("rafraichissement", CancellationToken.None);

        Assert.Equal(2, handler.Requests.Count);
    }

    [Fact]
    public async Task RevokeAsync_WhenCalled_ThenPostsTokenToRevokeEndpoint()
    {
        var handler = new RecordingHandler(_ => new HttpResponseMessage(HttpStatusCode.OK));
        var client = new GoogleOAuthClient(new HttpClient(handler), Client);

        await client.RevokeAsync("rafraichissement", CancellationToken.None);

        var request = Assert.Single(handler.Requests);
        Assert.Equal((HttpMethod.Post, GoogleOAuthClient.RevokeEndpoint, "token=rafraichissement"), (request.Method, request.Uri.AbsoluteUri, request.Text));
    }

    [Fact]
    public async Task RevokeAsync_WhenTokenAlreadyInvalid_ThenSucceeds()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.BadRequest, """{"error":"invalid_token"}"""))), Client);

        var exception = await Record.ExceptionAsync(() => client.RevokeAsync("rafraichissement", CancellationToken.None));

        Assert.Null(exception);
    }

    [Fact]
    public async Task RevokeAsync_WhenGoogleFails_ThenFailsWithFixedMessage()
    {
        var client = new GoogleOAuthClient(new HttpClient(new RecordingHandler(_ => RecordingHandler.Json(HttpStatusCode.InternalServerError, $$"""{"error":"{{Secret}}"}"""))), Client);

        var exception = await Assert.ThrowsAsync<SyncException>(() => client.RevokeAsync("rafraichissement", CancellationToken.None));

        Assert.Equal(GoogleMessages.RevokeFailed, exception.Message);
    }
}
