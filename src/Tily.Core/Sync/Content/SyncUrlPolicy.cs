namespace Tily.Core.Sync.Content;

public static class SyncUrlPolicy
{
    public const int MaxLength = 2048;

    private const int MaxInputLength = 8192;
    private const string Localhost = "localhost";
    private static readonly string[] PrivateSuffixes = [".localhost", ".local", ".internal", ".home.arpa", ".lan"];

    public static string? Reduce(string? url)
    {
        if (url is not { Length: > 0 and <= MaxInputLength } || !Uri.TryCreate(url, UriKind.Absolute, out var uri))
        {
            return null;
        }

        if ((uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) || uri.UserInfo.Length > 0 || uri.HostNameType != UriHostNameType.Dns)
        {
            return null;
        }

        var host = uri.IdnHost.ToLowerInvariant();
        if (!IsPublicHost(host))
        {
            return null;
        }

        var reduced = $"{uri.Scheme}://{host}{PortOf(uri)}{uri.AbsolutePath}";
        return reduced.Length <= MaxLength ? reduced : null;
    }

    public static string? HostOf(string? reduced) =>
        reduced is not null && Uri.TryCreate(reduced, UriKind.Absolute, out var uri) && uri.HostNameType == UriHostNameType.Dns
            ? uri.IdnHost.ToLowerInvariant() + PortOf(uri)
            : null;

    private static bool IsPublicHost(string host) =>
        host.Contains('.')
        && !host.EndsWith('.')
        && !host.StartsWith('.')
        && host != Localhost
        && !PrivateSuffixes.Any(suffix => host.EndsWith(suffix, StringComparison.Ordinal));

    private static string PortOf(Uri uri) => uri.IsDefaultPort ? string.Empty : $":{uri.Port}";
}
