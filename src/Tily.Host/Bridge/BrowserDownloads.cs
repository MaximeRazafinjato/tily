using System.Runtime.InteropServices;
using Microsoft.UI.Dispatching;
using Microsoft.Web.WebView2.Core;
using Tily.Core.Browser;
using Windows.Foundation;

namespace Tily.Host.Bridge;

internal sealed class BrowserDownloads(DispatcherQueue dispatcher, Action<object> post) : IDisposable
{
    private static readonly TimeSpan AnswerTimeout = TimeSpan.FromMinutes(2);

    private readonly Dictionary<string, PendingDownloadModel> _pending = new();

    public void Start(string paneId, CoreWebView2 source, CoreWebView2DownloadStartingEventArgs args)
    {
        var fileName = Path.GetFileName(args.ResultFilePath);
        var name = DownloadPolicy.DisplayName(fileName);
        if (DownloadPolicy.IsBlocked(fileName))
        {
            args.Cancel = true;
            post(new { type = "browser.downloadBlocked", pane = paneId, name });
            return;
        }

        args.Handled = true;
        var id = Guid.NewGuid().ToString("N");
        var timer = dispatcher.CreateTimer();
        timer.Interval = AnswerTimeout;
        timer.IsRepeating = false;
        timer.Tick += (_, _) => Expire(id);
        _pending[id] = new PendingDownloadModel(paneId, args, args.GetDeferral(), timer);
        timer.Start();
        var operation = args.DownloadOperation;
        var size = operation.TotalBytesToReceive is long total && total > 0 ? total : (long?)null;
        var host = DownloadPolicy.HostOf(operation.Uri) ?? DownloadPolicy.HostOf(source.Source) ?? string.Empty;
        post(new { type = "browser.download", pane = paneId, id, name, size, host });
    }

    public void Answer(string? paneId, string? id, bool confirmed)
    {
        if (id is not null && _pending.TryGetValue(id, out var download) && download.PaneId == paneId)
        {
            Finish(id, confirmed);
        }
    }

    public void Forget(string paneId)
    {
        foreach (var id in _pending.Where(entry => entry.Value.PaneId == paneId).Select(entry => entry.Key).ToList())
        {
            Finish(id, false);
        }
    }

    public void Dispose()
    {
        foreach (var id in _pending.Keys.ToList())
        {
            Finish(id, false);
        }
    }

    private void Expire(string id)
    {
        if (_pending.TryGetValue(id, out var download))
        {
            Finish(id, false);
            post(new { type = "browser.downloadExpired", pane = download.PaneId, id });
        }
    }

    private void Finish(string id, bool confirmed)
    {
        if (!_pending.Remove(id, out var download))
        {
            return;
        }

        download.Timer.Stop();
        try
        {
            download.Args.Cancel = !confirmed;
            download.Deferral.Complete();
        }
        catch (COMException)
        {
        }
    }

    private sealed record PendingDownloadModel(string PaneId, CoreWebView2DownloadStartingEventArgs Args, Deferral Deferral, DispatcherQueueTimer Timer);
}
