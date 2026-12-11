using System.Text;

namespace Tily.Core.Sync.Google;

internal static class GoogleLoopbackRequest
{
    private const string HostHeader = "Host";
    private const string HttpVersionPrefix = "HTTP/1.";

    public static GoogleLoopbackRequestModel? Parse(byte[]? head)
    {
        if (head is null)
        {
            return null;
        }

        var lines = Encoding.Latin1.GetString(head).Split("\r\n");
        var requestLine = lines[0].Split(' ');
        if (requestLine.Length != 3 || !requestLine[2].StartsWith(HttpVersionPrefix, StringComparison.Ordinal) || !requestLine[1].StartsWith('/'))
        {
            return null;
        }

        string? host = null;
        var hosts = 0;
        foreach (var line in lines.Skip(1))
        {
            var separator = line.IndexOf(':');
            if (separator <= 0)
            {
                return null;
            }

            if (string.Equals(line[..separator], HostHeader, StringComparison.OrdinalIgnoreCase))
            {
                hosts++;
                host = line[(separator + 1)..].Trim(' ', '\t');
            }
        }

        var target = requestLine[1];
        var queryStart = target.IndexOf('?');
        var path = queryStart < 0 ? target : target[..queryStart];
        var query = queryStart < 0 ? new Dictionary<string, string>() : QueryOf(target[(queryStart + 1)..]);
        return new GoogleLoopbackRequestModel(requestLine[0], path, hosts == 1 ? host : null, query);
    }

    private static Dictionary<string, string>? QueryOf(string query)
    {
        var parameters = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var pair in query.Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var separator = pair.IndexOf('=');
            var name = Unescape(separator < 0 ? pair : pair[..separator]);
            var value = separator < 0 ? string.Empty : Unescape(pair[(separator + 1)..]);
            if (name is null || value is null || !parameters.TryAdd(name, value))
            {
                return null;
            }
        }

        return parameters;
    }

    private static string? Unescape(string value)
    {
        try
        {
            return Uri.UnescapeDataString(value.Replace('+', ' '));
        }
        catch (UriFormatException)
        {
            return null;
        }
    }
}
