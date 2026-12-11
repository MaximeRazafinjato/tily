using Tily.Core.Sync.Engine;
using Tily.Core.Sync.Local;

namespace Tily.Core.Sync;

public sealed partial class SyncCoordinator
{
    public async Task<SyncSendResultModel> SendAsync(SyncSendRequestModel request, CancellationToken token)
    {
        var registry = await engine.RefreshRegistryAsync(token);
        if (registry.ThisDeviceRemoved)
        {
            throw new SyncRemoteStateException(SyncRemoteStatus.ThisRemoved, SyncMessages.DeviceRemoved);
        }

        var departure = await AdoptDepartureAsync(request.Settings, token);
        var sync = AdoptGenesis(registry);
        var deviceId = registry.Devices.First(device => device.Current).Id;
        var versions = await engine.VersionsAsync(token);
        var included = sync.Categories.Included().Where(category => !(request.Automatic && category == SyncCategory.Text)).ToList();
        var exports = ReadExports(request.Settings, sync, included, null);
        var warnings = new List<string>(departure);
        if (exports.SessionError is { } sessionError)
        {
            warnings.Add(sessionError);
        }

        var plan = PlanOf(included, exports, sync, versions, request.Force);
        if (plan.AwaitingSession)
        {
            warnings.Add(SyncCoordinatorMessages.FetchSessionFirst);
        }

        var conflicts = new List<SyncCategory>(plan.Conflicts);
        var sent = new List<SyncUploadModel>();
        var sessionVersion = plan.SessionKept ? sync.AcceptedFor(SyncCategory.Session)?.Version : null;
        foreach (var category in plan.Send)
        {
            if (SyncCategories.DependsOnSession(category) && sessionVersion is null)
            {
                conflicts.Add(category);
                continue;
            }

            var accepted = Settings().AcceptedFor(category);
            var version = Math.Max(versions.VersionOf(category), accepted?.Version ?? 0) + 1;
            var upload = await engine.UploadAsync(category, exports.Payload(category, sessionVersion ?? 0)!, version, token);
            if (upload.Conflict)
            {
                conflicts.Add(category);
                continue;
            }

            var fingerprint = exports.Fingerprint(category)!;
            Update(current => current.WithAccepted(category, new SyncAcceptedModel(version, fingerprint, upload.Blob, deviceId, time.GetUtcNow())));
            if (category == SyncCategory.Session)
            {
                sessionVersion = version;
                _structure.Save(version, exports.Structure);
            }
            else if (SyncCategories.DependsOnSession(category))
            {
                _structure.Carry([category], sessionVersion!.Value);
            }

            sent.Add(upload);
        }

        return new SyncSendResultModel(registry, sent, conflicts.Distinct().Order().ToList(), warnings);
    }

    private SyncSendPlanModel PlanOf(
        IReadOnlyList<SyncCategory> included,
        SyncLocalExports exports,
        SyncSettingsModel sync,
        SyncRemoteVersionsModel versions,
        bool force)
    {
        var send = new List<SyncCategory>();
        var conflicts = new List<SyncCategory>();
        var awaitingSession = false;
        var session = included.Contains(SyncCategory.Session) ? DecisionOf(SyncCategory.Session, exports, sync, versions, force) : SyncSendDecision.Skip;
        var sessionAccepted = sync.AcceptedFor(SyncCategory.Session);
        var sessionKept = session == SyncSendDecision.Unchanged && versions.VersionOf(SyncCategory.Session) <= sessionAccepted!.Version;
        foreach (var category in included)
        {
            var decision = category switch
            {
                SyncCategory.Session => session,
                _ when !SyncCategories.DependsOnSession(category) => DecisionOf(category, exports, sync, versions, force),
                _ when session == SyncSendDecision.Send => AlongWithSession(category, exports, sync, versions, force),
                _ when sessionKept => CarriedAgain(category, DecisionOf(category, exports, sync, versions, force), sessionAccepted!.Version, sync, versions),
                _ => Blocked(category, exports, sync, session)
            };
            if (decision == SyncSendDecision.Send)
            {
                send.Add(category);
            }
            else if (decision == SyncSendDecision.Conflict)
            {
                conflicts.Add(category);
            }

            awaitingSession |= decision == SyncSendDecision.AwaitingSession;
        }

        return new SyncSendPlanModel(send.Order().ToList(), conflicts, sessionKept, awaitingSession);
    }

    private static SyncSendDecision DecisionOf(SyncCategory category, SyncLocalExports exports, SyncSettingsModel sync, SyncRemoteVersionsModel versions, bool force)
    {
        if (exports.Fingerprint(category) is not { } fingerprint)
        {
            return SyncSendDecision.Skip;
        }

        var accepted = sync.AcceptedFor(category);
        if (accepted is not null && string.Equals(fingerprint, accepted.Fingerprint, StringComparison.Ordinal))
        {
            return SyncSendDecision.Unchanged;
        }

        return IsBehind(category, accepted, versions) && !force ? SyncSendDecision.Conflict : SyncSendDecision.Send;
    }

    private SyncSendDecision CarriedAgain(SyncCategory category, SyncSendDecision decision, long sessionVersion, SyncSettingsModel sync, SyncRemoteVersionsModel versions) =>
        decision == SyncSendDecision.Unchanged
        && _structure.CarriedBy(category) is { } carried
        && carried != sessionVersion
        && !IsBehind(category, sync.AcceptedFor(category), versions)
            ? SyncSendDecision.Send
            : decision;

    private static SyncSendDecision AlongWithSession(SyncCategory category, SyncLocalExports exports, SyncSettingsModel sync, SyncRemoteVersionsModel versions, bool force)
    {
        if (exports.Fingerprint(category) is null)
        {
            return SyncSendDecision.Skip;
        }

        return IsBehind(category, sync.AcceptedFor(category), versions) && !force ? SyncSendDecision.Conflict : SyncSendDecision.Send;
    }

    private static SyncSendDecision Blocked(SyncCategory category, SyncLocalExports exports, SyncSettingsModel sync, SyncSendDecision session)
    {
        if (exports.Fingerprint(category) is not { } fingerprint)
        {
            return SyncSendDecision.Skip;
        }

        if (string.Equals(fingerprint, sync.AcceptedFor(category)?.Fingerprint, StringComparison.Ordinal))
        {
            return SyncSendDecision.Unchanged;
        }

        return session == SyncSendDecision.Unchanged ? SyncSendDecision.AwaitingSession : SyncSendDecision.Conflict;
    }

    private static bool IsBehind(SyncCategory category, SyncAcceptedModel? accepted, SyncRemoteVersionsModel versions) =>
        versions.VersionOf(category) > (accepted?.Version ?? 0);

    private enum SyncSendDecision
    {
        Skip,
        Unchanged,
        Conflict,
        AwaitingSession,
        Send
    }

    private sealed record SyncSendPlanModel(IReadOnlyList<SyncCategory> Send, IReadOnlyList<SyncCategory> Conflicts, bool SessionKept, bool AwaitingSession);
}
