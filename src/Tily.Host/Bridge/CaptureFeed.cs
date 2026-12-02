using System.Globalization;
using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.Web.WebView2.Core;
using Tily.Core.Captures;
using Tily.Core.StatusLog;

namespace Tily.Host.Bridge;

public sealed class CaptureFeed
{
    private const int MaxImageBytes = 20 * 1024 * 1024;

    private readonly Action<object> _post;
    private readonly Func<CoreWebView2?> _core;
    private readonly DispatcherQueue _dispatcher;
    private readonly string _folder;
    private readonly string _dataDirectory;

    public CaptureFeed(Action<object> post, Func<CoreWebView2?> core, DispatcherQueue dispatcher, string dataDirectory)
    {
        _post = post;
        _core = core;
        _dispatcher = dispatcher;
        _dataDirectory = dataDirectory;
        _folder = Path.Combine(dataDirectory, CaptureFiles.FolderName);
    }

    public void Handle(BridgeCommandModel command)
    {
        switch (command.Type)
        {
            case "capture.window":
                _dispatcher.TryEnqueue(() => _ = CaptureWindowAsync(command.Request));
                break;
            case "capture.save":
                _ = Task.Run(() => Save(command.Request, command.Content));
                break;
            case "capture.read":
                _ = Task.Run(() => Read(command.Request, command.Name));
                break;
            default:
                throw new InvalidOperationException($"Commande inconnue : {command.Type}");
        }
    }

    private async Task CaptureWindowAsync(int request)
    {
        try
        {
            var core = _core() ?? throw new InvalidOperationException("L’interface de Tily n’est pas prête.");
            using var stream = new MemoryStream();
            await core.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream.AsRandomAccessStream());
            _post(new { type = "capture.taken", request, png = Convert.ToBase64String(stream.ToArray()) });
        }
        catch (Exception exception) when (exception is InvalidOperationException or COMException)
        {
            _post(new { type = "capture.failed", request, message = UserErrorMessage.Of(exception) });
        }
    }

    private void Read(int request, string? name)
    {
        try
        {
            _post(new { type = "capture.read", request, png = Convert.ToBase64String(CaptureFiles.Read(_dataDirectory, name)) });
        }
        catch (Exception exception) when (exception is InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _post(new { type = "capture.failed", request, message = UserErrorMessage.Of(exception) });
        }
    }

    private void Save(int request, string? content)
    {
        try
        {
            var bytes = Convert.FromBase64String(content ?? string.Empty);
            if (bytes.Length == 0 || bytes.Length > MaxImageBytes)
            {
                throw new InvalidOperationException("Capture vide ou trop lourde : 20 Mo au plus.");
            }

            Directory.CreateDirectory(_folder);
            var path = Path.Combine(_folder, $"capture-{DateTime.Now.ToString("yyyyMMdd-HHmmss-fff", CultureInfo.InvariantCulture)}.png");
            File.WriteAllBytes(path, bytes);
            _post(new { type = "capture.saved", request, path });
        }
        catch (Exception exception) when (exception is FormatException or InvalidOperationException or IOException or UnauthorizedAccessException)
        {
            _post(new { type = "capture.failed", request, message = exception is FormatException ? "Image de la capture illisible." : UserErrorMessage.Of(exception) });
        }
    }
}
