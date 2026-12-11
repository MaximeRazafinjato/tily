using Tily.Core.Session;
using Tily.Core.Sync;
using Tily.Core.Sync.Content;
using Tily.Core.Sync.Local;

namespace Tily.Host.Bridge;

public sealed partial class SyncFeed
{
    private SyncPendingModel? _pending;
    private long _requests;
    private long? _appliedRequest;
    private long? _rescueRequest;
    private IReadOnlySet<string>? _appliedIds;
    private SyncApplicationModel? _awaitedApplication;
    private bool _awaitingSave;

    private async Task SendCoreAsync(bool force, bool automatic, CancellationToken token)
    {
        RequireReady();
        var result = await _coordinator.SendAsync(new SyncSendRequestModel(_options.Settings(), force, automatic), token);
        ObserveRegistry(result.Registry);
        lock (_lock)
        {
            _conflicts = result.Conflicts;
        }

        foreach (var warning in result.Warnings)
        {
            _options.PostMain(new { type = "sync.warning", message = warning });
        }
    }

    private async Task FetchCoreAsync(bool automatic, CancellationToken token)
    {
        RequireReady();
        var result = await _coordinator.FetchAsync(new SyncFetchRequestModel(_options.Settings(), automatic, _options.RunningPanes(), _options.DetachedWindows()), token);
        ObserveRegistry(result.Registry);
        foreach (var kind in result.Alerts.Distinct())
        {
            _options.PostMain(new { type = "sync.alert", kind });
        }

        if (result.Pending is not { } pending)
        {
            if (!automatic || result.Warnings.Count > 0)
            {
                _options.PostMain(new { type = "sync.applied", categories = Array.Empty<string>(), warnings = result.Warnings, message = result.UpToDate ? SyncCoordinatorMessages.UpToDate : null });
            }

            return;
        }

        var replaced = SwapPending(pending);
        if (replaced is not null)
        {
            _options.PostMain(new { type = "sync.previewClosed", id = replaced.Id });
        }

        _previewTimer.Change(PreviewLifetime, Timeout.InfiniteTimeSpan);
        _options.PostMain(new { type = "sync.preview", preview = PreviewOf(pending.Preview) });
    }

    private void Accept(string? id, bool validate, SyncApplyMode mode)
    {
        var pending = TakePending(id);
        if (pending is null)
        {
            _options.PostMain(new { type = "sync.previewClosed", id });
            throw new SyncException(SyncCoordinatorMessages.OutdatedPreview);
        }

        var request = Interlocked.Increment(ref _requests);
        var application = _coordinator.Apply(pending, validate, request, mode);
        Publish(application, request, false);
    }

    private void Restore(string? id)
    {
        var request = Interlocked.Increment(ref _requests);
        var application = _coordinator.Restore(id ?? string.Empty);
        if (application.Session is not null)
        {
            _marker.Write(new SyncRescueModel(request, application.Backup, DateTimeOffset.UtcNow, SyncRescuePhase.Sent, 0));
        }

        Publish(application, request, true);
    }

    private void AnswerRescue(bool confirmed)
    {
        SyncRescueModel? rescue;
        lock (_lock)
        {
            rescue = _rescue;
            _rescue = null;
        }

        if (rescue is null)
        {
            return;
        }

        _marker.Delete();
        if (!confirmed)
        {
            return;
        }

        var request = Interlocked.Increment(ref _requests);
        try
        {
            var application = _coordinator.Restore(rescue.Backup);
            if (application.Session is null)
            {
                _options.PostMain(new { type = "sync.rescueFailed", message = SyncFeedMessages.RescueWithoutSession });
            }
            else
            {
                lock (_lock)
                {
                    _rescueRequest = request;
                }
            }

            Publish(application, request, true);
        }
        catch
        {
            _options.PostMain(new { type = "sync.rescueFailed", message = SyncFeedMessages.RescueFailed });
            throw;
        }
    }

    private void Publish(SyncApplicationModel application, long request, bool restore)
    {
        if (application.SettingsChanged)
        {
            _options.ReloadSettings();
        }

        SetQuarantine(application.Quarantine, true);
        lock (_lock)
        {
            _conflicts = _conflicts.Except(application.Categories).ToList();
            if (application.Session is { } applied)
            {
                _appliedRequest = request;
                _appliedIds = SyncQuarantineModel.IdsOf(applied);
                _awaitingSave = false;
                _awaitedApplication = application;
            }
        }

        if (application.Session is { } session)
        {
            _options.PostMain(new { type = "sync.applySession", request, session, text = application.Text, restore });
            return;
        }

        PostApplied(application.Categories, application.Warnings);
    }

    private void PostApplied(IEnumerable<SyncCategory> categories, IReadOnlyList<string> warnings) =>
        _options.PostMain(new { type = "sync.applied", categories = categories.Select(SyncCategories.Id).ToList(), warnings });

    private void SessionApplied(long request)
    {
        SyncApplicationModel? application;
        lock (_lock)
        {
            if (_appliedRequest != request)
            {
                return;
            }

            _awaitingSave = true;
            application = _awaitedApplication;
            _awaitedApplication = null;
            if (_rescueRequest == request)
            {
                _rescueRequest = null;
            }
        }

        _marker.Advance(SyncRescuePhase.Applied);
        if (application is not null)
        {
            PostApplied(application.Categories, application.Warnings);
        }
    }

    private void ApplyFailed(long request)
    {
        bool rescue;
        SyncApplicationModel? application;
        lock (_lock)
        {
            if (_appliedRequest != request)
            {
                return;
            }

            rescue = _rescueRequest == request;
            application = _awaitedApplication;
            _appliedRequest = null;
            _appliedIds = null;
            _awaitingSave = false;
            _awaitedApplication = null;
            _rescueRequest = null;
        }

        _marker.Delete();
        if (rescue)
        {
            _options.PostMain(new { type = "sync.rescueFailed", message = SyncFeedMessages.RescueFailed });
        }
        else if (application is { SettingsChanged: true })
        {
            PostApplied(application.Categories.Where(category => !CarriedBySession(category)), application.Warnings.Prepend(SyncFeedMessages.SessionApplyFailed).ToList());
        }
        else
        {
            _options.PostMain(new { type = "sync.warning", message = SyncFeedMessages.ApplyFailed });
        }
    }

    private static bool CarriedBySession(SyncCategory category) => category == SyncCategory.Session || SyncCategories.DependsOnSession(category);

    private bool TakeAppliedSave(SessionModel session)
    {
        lock (_lock)
        {
            if (!_awaitingSave || _appliedIds is not { } applied || !SyncQuarantineModel.IdsOf(session).Any(applied.Contains))
            {
                return false;
            }

            _awaitingSave = false;
            _appliedRequest = null;
            _appliedIds = null;
            return true;
        }
    }

    private void CheckInBackground(bool fetch) =>
        RunInBackground(null, true, async token =>
        {
            if (!IsConnected || !_coordinator.Settings().Enabled)
            {
                return;
            }

            await InspectAsync(token);
            if (fetch && PhaseIs(SyncFeedPhase.Ready))
            {
                await FetchCoreAsync(true, token);
            }
        });

    private void SendAutomatically() =>
        RunInBackground(SyncFeedOperation.Sending, true, async token =>
        {
            var sync = _coordinator.Settings();
            if (IsConnected && sync.Enabled && sync.Mode == SyncMode.Automatic && Rescue is null && PhaseIs(SyncFeedPhase.Ready))
            {
                await SendCoreAsync(false, true, token);
            }
        });

    private SyncPendingModel? SwapPending(SyncPendingModel pending)
    {
        lock (_lock)
        {
            var previous = _pending;
            _pending = pending;
            return previous;
        }
    }

    private SyncPendingModel? TakePending(string? id)
    {
        lock (_lock)
        {
            if (_pending is not { } pending || !string.Equals(pending.Id, id, StringComparison.Ordinal))
            {
                return null;
            }

            _pending = null;
            return pending;
        }
    }

    private void ForgetPreview()
    {
        SyncPendingModel? pending;
        lock (_lock)
        {
            pending = _pending;
            _pending = null;
        }

        if (pending is not null)
        {
            _options.PostMain(new { type = "sync.previewClosed", id = pending.Id });
        }
    }

    private void ExpirePreview() => ForgetPreview();

    private static object PreviewOf(SyncPreviewModel preview) => new
    {
        id = preview.Id,
        from = preview.From,
        automatic = preview.Automatic,
        categories = preview.Categories.Select(category => new
        {
            category = category.Category,
            version = category.Version,
            changes = category.Changes,
            omitted = category.OmittedChanges > 0 ? category.OmittedChanges : (int?)null
        }).ToList(),
        session = preview.Session,
        merge = preview.Merge,
        mergeRefused = preview.MergeRefused,
        mode = preview.Mode,
        reinstate = preview.Reinstate,
        notes = preview.Notes,
        text = preview.Text,
        addresses = preview.Addresses,
        conflicts = preview.Conflicts,
        warnings = preview.Warnings
    };
}
