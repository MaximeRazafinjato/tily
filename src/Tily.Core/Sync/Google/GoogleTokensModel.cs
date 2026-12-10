namespace Tily.Core.Sync.Google;

public sealed record GoogleTokensModel(string AccessToken, string RefreshToken, DateTimeOffset ExpiresAt)
{
    public override string ToString() => nameof(GoogleTokensModel);
}
