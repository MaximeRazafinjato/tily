using System.Net;
using System.Text.Json;

namespace Tily.Core.Sync.Google;

public sealed class GoogleOAuthClient(HttpClient http, GoogleClientModel client, TimeProvider? time = null)
{
    public const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";
    public const string TokenEndpoint = "https://oauth2.googleapis.com/token";
    public const string RevokeEndpoint = "https://oauth2.googleapis.com/revoke";
    public const string Scope = "https://www.googleapis.com/auth/drive.appdata";

    private const long MaxResponseBytes = 64 * 1024;
    private const string InvalidGrant = "invalid_grant";
    private const string InvalidToken = "invalid_token";
    private static readonly TimeSpan ExpiryMargin = TimeSpan.FromSeconds(60);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly Lock _cacheLock = new();
    private CachedAccessToken? _cached;

    public string AuthorizationUrl(string redirectUri, GooglePkceModel pkce)
    {
        var parameters = new (string Name, string Value)[]
        {
            ("client_id", client.ClientId),
            ("redirect_uri", redirectUri),
            ("response_type", "code"),
            ("scope", Scope),
            ("code_challenge", pkce.Challenge),
            ("code_challenge_method", "S256"),
            ("state", pkce.State),
            ("access_type", "offline"),
            ("prompt", "consent")
        };
        return AuthorizationEndpoint + "?" + string.Join('&', parameters.Select(parameter => $"{parameter.Name}={Uri.EscapeDataString(parameter.Value)}"));
    }

    public async Task<GoogleTokensModel> ExchangeAsync(string code, string redirectUri, string verifier, CancellationToken token)
    {
        using var response = await PostTokenAsync(
        [
            new("grant_type", "authorization_code"),
            new("code", code),
            new("redirect_uri", redirectUri),
            new("code_verifier", verifier)
        ], token);
        if (!response.IsSuccessStatusCode)
        {
            var error = await ErrorBodyAsync(response, token);
            throw new SyncException(ErrorOf(response.StatusCode, error) == InvalidGrant ? SyncMessages.GoogleRefused : FailureMessage(response.StatusCode, error));
        }

        var answer = TokenAnswerOf(await GoogleHttp.ReadAsync(response.Content, MaxResponseBytes, GoogleMessages.InvalidResponse, GoogleHttp.RequestTimeout, token));
        if (answer.RefreshToken is not { Length: > 0 } refreshToken)
        {
            await RevokeQuietlyAsync(answer.AccessToken, token);
            throw new SyncException(GoogleMessages.MissingRefreshToken);
        }

        if (!HasExactScope(answer.Scope))
        {
            await RevokeQuietlyAsync(refreshToken, token);
            throw new SyncException(GoogleMessages.ScopeRefused);
        }

        var tokens = new GoogleTokensModel(answer.AccessToken, refreshToken, answer.ExpiresAt);
        Remember(refreshToken, answer.AccessToken, answer.ExpiresAt);
        return tokens;
    }

    public async Task<string> AccessTokenAsync(string refreshToken, CancellationToken token)
    {
        lock (_cacheLock)
        {
            if (_cached is { } cached && cached.RefreshToken == refreshToken && _time.GetUtcNow() < cached.ExpiresAt - ExpiryMargin)
            {
                return cached.AccessToken;
            }
        }

        using var response = await PostTokenAsync(
        [
            new("grant_type", "refresh_token"),
            new("refresh_token", refreshToken)
        ], token);
        if (!response.IsSuccessStatusCode)
        {
            var error = await ErrorBodyAsync(response, token);
            if (ErrorOf(response.StatusCode, error) == InvalidGrant)
            {
                ForgetAccessToken();
                throw new SyncAccessRevokedException();
            }

            throw new SyncException(FailureMessage(response.StatusCode, error));
        }

        var answer = TokenAnswerOf(await GoogleHttp.ReadAsync(response.Content, MaxResponseBytes, GoogleMessages.InvalidResponse, GoogleHttp.RequestTimeout, token));
        Remember(refreshToken, answer.AccessToken, answer.ExpiresAt);
        return answer.AccessToken;
    }

    public void ForgetAccessToken()
    {
        lock (_cacheLock)
        {
            _cached = null;
        }
    }

    public async Task RevokeAsync(string token, CancellationToken cancellation)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, RevokeEndpoint)
        {
            Content = new FormUrlEncodedContent([new KeyValuePair<string, string>("token", token)])
        };
        using var response = await GoogleHttp.SendAsync(http, request, GoogleHttp.RequestTimeout, cancellation);
        ForgetAccessToken();
        if (response.IsSuccessStatusCode)
        {
            return;
        }

        if (response.StatusCode != HttpStatusCode.BadRequest || ErrorOf(response.StatusCode, await ErrorBodyAsync(response, cancellation)) is not (InvalidToken or InvalidGrant))
        {
            throw new SyncException(GoogleMessages.RevokeFailed);
        }
    }

    private async Task<HttpResponseMessage> PostTokenAsync(List<KeyValuePair<string, string>> fields, CancellationToken token)
    {
        fields.Add(new("client_id", client.ClientId));
        if (!string.IsNullOrEmpty(client.ClientSecret))
        {
            fields.Add(new("client_secret", client.ClientSecret));
        }

        using var request = new HttpRequestMessage(HttpMethod.Post, TokenEndpoint) { Content = new FormUrlEncodedContent(fields) };
        return await GoogleHttp.SendAsync(http, request, GoogleHttp.RequestTimeout, token);
    }

    private async Task RevokeQuietlyAsync(string token, CancellationToken cancellation)
    {
        try
        {
            await RevokeAsync(token, cancellation);
        }
        catch (SyncException)
        {
        }
    }

    private void Remember(string refreshToken, string accessToken, DateTimeOffset expiresAt)
    {
        lock (_cacheLock)
        {
            _cached = new CachedAccessToken(refreshToken, accessToken, expiresAt);
        }
    }

    private TokenAnswer TokenAnswerOf(byte[] body)
    {
        using var document = GoogleHttp.ParseJson(body);
        var root = document.RootElement;
        var accessToken = GoogleHttp.StringOf(root, "access_token");
        if (accessToken is not { Length: > 0 }
            || !root.TryGetProperty("expires_in", out var expiresIn)
            || expiresIn.ValueKind != JsonValueKind.Number
            || !expiresIn.TryGetInt32(out var seconds)
            || seconds <= 0)
        {
            throw new SyncException(GoogleMessages.InvalidResponse);
        }

        return new TokenAnswer(accessToken, GoogleHttp.StringOf(root, "refresh_token"), GoogleHttp.StringOf(root, "scope"), _time.GetUtcNow().AddSeconds(seconds));
    }

    private static async Task<byte[]> ErrorBodyAsync(HttpResponseMessage response, CancellationToken token)
    {
        try
        {
            return await GoogleHttp.ReadAsync(response.Content, MaxResponseBytes, GoogleMessages.InvalidResponse, GoogleHttp.RequestTimeout, token);
        }
        catch (SyncException)
        {
            return [];
        }
    }

    private static bool HasExactScope(string? scope) =>
        scope?.Split(' ', StringSplitOptions.RemoveEmptyEntries) is [Scope];

    private static string FailureMessage(HttpStatusCode status, byte[] body) =>
        ErrorOf(status, body) is "invalid_client" or "unauthorized_client"
            ? GoogleMessages.ClientRefused
            : GoogleHttp.StatusMessage(status);

    private static string? ErrorOf(HttpStatusCode status, byte[] body)
    {
        if (status is not (HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized))
        {
            return null;
        }

        try
        {
            using var document = JsonDocument.Parse(body);
            return GoogleHttp.StringOf(document.RootElement, "error");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private sealed record TokenAnswer(string AccessToken, string? RefreshToken, string? Scope, DateTimeOffset ExpiresAt);

    private sealed record CachedAccessToken(string RefreshToken, string AccessToken, DateTimeOffset ExpiresAt);
}
