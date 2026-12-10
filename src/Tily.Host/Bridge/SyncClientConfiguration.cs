using System.Reflection;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Google;

namespace Tily.Host.Bridge;

public static class SyncClientConfiguration
{
    private const string ClientIdVariable = "TILY_GOOGLE_CLIENT_ID";
    private const string ClientSecretVariable = "TILY_GOOGLE_CLIENT_SECRET";
    private const string ClientIdMetadata = "GoogleClientId";
    private const string ClientSecretMetadata = "GoogleClientSecret";

    public static GoogleClientModel Resolve()
    {
        var clientId = Environment.GetEnvironmentVariable(ClientIdVariable);
        return string.IsNullOrWhiteSpace(clientId)
            ? new GoogleClientModel(Metadata(ClientIdMetadata), Metadata(ClientSecretMetadata))
            : new GoogleClientModel(clientId.Trim(), Environment.GetEnvironmentVariable(ClientSecretVariable)?.Trim() ?? string.Empty);
    }

    public static string? FakeDrive()
    {
#if DEBUG
        var directory = Environment.GetEnvironmentVariable("TILY_SYNC_FAKE_DRIVE_DIR");
        return SyncPathPolicy.IsLexicallySafe(directory) ? directory : null;
#else
        return null;
#endif
    }

    private static string Metadata(string key) =>
        typeof(SyncClientConfiguration).Assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => string.Equals(attribute.Key, key, StringComparison.Ordinal))?.Value?.Trim() ?? string.Empty;
}
