namespace Tily.Core.Sync.Google;

public sealed record GoogleClientModel(string ClientId, string ClientSecret)
{
    public bool IsConfigured => !string.IsNullOrWhiteSpace(ClientId);
}
