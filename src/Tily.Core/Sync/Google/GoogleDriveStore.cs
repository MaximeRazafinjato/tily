using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tily.Core.Session;
using Tily.Core.Sync.Store;

namespace Tily.Core.Sync.Google;

public sealed class GoogleDriveStore(HttpClient http, Func<CancellationToken, Task<string>> accessToken, Action? accessTokenRejected = null, TimeSpan? requestTimeout = null) : ISyncStore
{
    public const string FilesEndpoint = "https://www.googleapis.com/drive/v3/files";
    public const string UploadEndpoint = "https://www.googleapis.com/upload/drive/v3/files";
    public const string AboutEndpoint = "https://www.googleapis.com/drive/v3/about";
    public const string AppDataFolder = "appDataFolder";

    private const long MaxMetadataBytes = 4 * 1024 * 1024;
    private const int MaxPages = 100;
    private const int MaxFileIdLength = 256;

    private readonly TimeSpan _requestTimeout = requestTimeout ?? GoogleHttp.RequestTimeout;

    public async Task<IReadOnlyList<SyncRemoteFileModel>> ListAsync(CancellationToken token) =>
        (await ListEntriesAsync(token)).Where(file => SyncStoreNames.IsValid(file.Name)).ToList();

    private async Task<List<SyncRemoteFileModel>> ListEntriesAsync(CancellationToken token)
    {
        var files = new List<SyncRemoteFileModel>();
        string? pageToken = null;
        for (var page = 0; page < MaxPages; page++)
        {
            var url = $"{FilesEndpoint}?spaces={AppDataFolder}&fields={Uri.EscapeDataString("nextPageToken,files(id,name,size)")}&pageSize=1000"
                + (pageToken is null ? string.Empty : "&pageToken=" + Uri.EscapeDataString(pageToken));
            using var document = await ReadJsonAsync(() => new HttpRequestMessage(HttpMethod.Get, url), _requestTimeout, token);
            var root = document.RootElement;
            if (!root.TryGetProperty("files", out var entries) || entries.ValueKind != JsonValueKind.Array)
            {
                throw new SyncException(GoogleMessages.InvalidResponse);
            }

            files.AddRange(entries.EnumerateArray().Select(FileOf).OfType<SyncRemoteFileModel>());
            pageToken = GoogleHttp.StringOf(root, "nextPageToken");
            if (string.IsNullOrEmpty(pageToken))
            {
                return files;
            }
        }

        throw new SyncException(GoogleMessages.InvalidResponse);
    }

    public async Task<byte[]?> ReadAsync(SyncRemoteFileModel file, long maxBytes, CancellationToken token)
    {
        if (!IsFileId(file.Id))
        {
            return null;
        }

        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, FileUrl(file.Id) + "?alt=media"), _requestTimeout, token);
        if (response.StatusCode == HttpStatusCode.NotFound)
        {
            return null;
        }

        EnsureSuccess(response);
        return await GoogleHttp.ReadAsync(response.Content, maxBytes, SyncMessages.TooLarge, _requestTimeout, token);
    }

    public async Task<SyncRemoteFileModel> CreateAsync(string name, byte[] content, CancellationToken token)
    {
        if (!SyncStoreNames.IsValid(name))
        {
            throw new ArgumentException("Nom de fichier de synchronisation invalide.", nameof(name));
        }

        var boundary = RandomNumberGenerator.GetHexString(32, true);
        var body = MultipartBody(name, content, boundary);
        var url = $"{UploadEndpoint}?uploadType=multipart&fields={Uri.EscapeDataString("id,name")}";
        using var document = await ReadJsonAsync(() => new HttpRequestMessage(HttpMethod.Post, url) { Content = MultipartContentOf(body, boundary) }, GoogleHttp.UploadTimeout(_requestTimeout, body.LongLength), token);
        var id = GoogleHttp.StringOf(document.RootElement, "id");
        if (!IsFileId(id) || GoogleHttp.StringOf(document.RootElement, "name") != name)
        {
            throw new SyncException(GoogleMessages.InvalidResponse);
        }

        return new SyncRemoteFileModel(id!, name, content.LongLength);
    }

    public async Task DeleteAsync(string id, CancellationToken token)
    {
        if (!IsFileId(id))
        {
            return;
        }

        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Delete, FileUrl(id)), _requestTimeout, token);
        if (response.StatusCode != HttpStatusCode.NotFound)
        {
            EnsureSuccess(response);
        }
    }

    public async Task DeleteAllAsync(CancellationToken token)
    {
        foreach (var file in await ListEntriesAsync(token))
        {
            await DeleteAsync(file.Id, token);
        }
    }

    public async Task<GoogleAccountModel?> AccountAsync(CancellationToken token)
    {
        var url = $"{AboutEndpoint}?fields={Uri.EscapeDataString("user(emailAddress,displayName)")}";
        using var response = await SendAsync(() => new HttpRequestMessage(HttpMethod.Get, url), _requestTimeout, token);
        if (response.StatusCode == HttpStatusCode.Forbidden)
        {
            return null;
        }

        EnsureSuccess(response);
        using var document = GoogleHttp.ParseJson(await GoogleHttp.ReadAsync(response.Content, MaxMetadataBytes, GoogleMessages.InvalidResponse, _requestTimeout, token));
        if (!document.RootElement.TryGetProperty("user", out var user))
        {
            return null;
        }

        var email = Displayable(GoogleHttp.StringOf(user, "emailAddress"));
        var name = Displayable(GoogleHttp.StringOf(user, "displayName"));
        return email is null && name is null ? null : new GoogleAccountModel(email, name);
    }

    private async Task<JsonDocument> ReadJsonAsync(Func<HttpRequestMessage> request, TimeSpan timeout, CancellationToken token)
    {
        using var response = await SendAsync(request, timeout, token);
        EnsureSuccess(response);
        return GoogleHttp.ParseJson(await GoogleHttp.ReadAsync(response.Content, MaxMetadataBytes, GoogleMessages.InvalidResponse, _requestTimeout, token));
    }

    private async Task<HttpResponseMessage> SendAsync(Func<HttpRequestMessage> create, TimeSpan timeout, CancellationToken token)
    {
        var response = await SendOnceAsync(create, timeout, token);
        if (response.StatusCode != HttpStatusCode.Unauthorized || accessTokenRejected is null)
        {
            return response;
        }

        response.Dispose();
        accessTokenRejected();
        return await SendOnceAsync(create, timeout, token);
    }

    private async Task<HttpResponseMessage> SendOnceAsync(Func<HttpRequestMessage> create, TimeSpan timeout, CancellationToken token)
    {
        using var request = create();
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", await accessToken(token));
        return await GoogleHttp.SendAsync(http, request, timeout, token);
    }

    private static void EnsureSuccess(HttpResponseMessage response)
    {
        if (!response.IsSuccessStatusCode)
        {
            throw new SyncException(GoogleHttp.StatusMessage(response.StatusCode));
        }
    }

    private static SyncRemoteFileModel? FileOf(JsonElement entry)
    {
        var id = GoogleHttp.StringOf(entry, "id");
        var name = GoogleHttp.StringOf(entry, "name");
        if (!IsFileId(id))
        {
            return null;
        }

        var size = long.TryParse(GoogleHttp.StringOf(entry, "size"), NumberStyles.None, CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
        return new SyncRemoteFileModel(id!, name ?? string.Empty, size);
    }

    private static bool IsFileId(string? id) =>
        id is { Length: > 0 and <= MaxFileIdLength } && id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    private static string FileUrl(string id) => $"{FilesEndpoint}/{Uri.EscapeDataString(id)}";

    private static string? Displayable(string? text) =>
        SessionNames.Clean(text) is { Length: > 0 } cleaned ? cleaned : null;

    private static byte[] MultipartBody(string name, byte[] content, string boundary)
    {
        using var metadata = new MemoryStream();
        using (var writer = new Utf8JsonWriter(metadata))
        {
            writer.WriteStartObject();
            writer.WriteString("name", name);
            writer.WriteStartArray("parents");
            writer.WriteStringValue(AppDataFolder);
            writer.WriteEndArray();
            writer.WriteEndObject();
        }

        using var body = new MemoryStream();
        body.Write(Encoding.ASCII.GetBytes($"--{boundary}\r\nContent-Type: application/json; charset=UTF-8\r\n\r\n"));
        body.Write(metadata.ToArray());
        body.Write(Encoding.ASCII.GetBytes($"\r\n--{boundary}\r\nContent-Type: application/octet-stream\r\n\r\n"));
        body.Write(content);
        body.Write(Encoding.ASCII.GetBytes($"\r\n--{boundary}--\r\n"));
        return body.ToArray();
    }

    private static ByteArrayContent MultipartContentOf(byte[] body, string boundary)
    {
        var content = new ByteArrayContent(body);
        content.Headers.ContentType = MediaTypeHeaderValue.Parse($"multipart/related; boundary={boundary}");
        return content;
    }
}
