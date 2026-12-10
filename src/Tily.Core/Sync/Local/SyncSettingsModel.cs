using Tily.Core.Session;
using Tily.Core.Sync.Crypto;

namespace Tily.Core.Sync.Local;

public sealed record SyncSettingsModel
{
    public const int MaxDeviceNameLength = 64;
    public const int MaxAcceptedUrls = 500;
    public const int MaxApprovedFolders = 50;
    public const int MaxPendingUrls = 8;
    public const int MaxDeviceNotices = 32;
    public const int MaxAlerts = 10;
    public const int MaxUrlLength = 2048;
    public const int MaxFolderLength = 1024;
    public const string MissingGenesisMessage = "Version acceptée sans registre de synchronisation vérifié.";
    private const string FallbackDeviceName = "PC";

    public static SyncSettingsModel Default => new();

    public bool Enabled { get; init; }

    public SyncMode Mode { get; init; } = SyncMode.Manual;

    public SyncCategoriesModel Categories { get; init; } = SyncCategoriesModel.Default;

    public string DeviceName { get; init; } = CleanDeviceName(Environment.MachineName);

    public SyncAccountModel? Account { get; init; }

    public string? Genesis { get; init; }

    public IReadOnlyDictionary<string, SyncAcceptedModel> Accepted { get; init; } = new Dictionary<string, SyncAcceptedModel>();

    public IReadOnlyDictionary<string, long> Minimum { get; init; } = new Dictionary<string, long>();

    public IReadOnlyList<string> AcceptedUrls { get; init; } = [];

    public IReadOnlyList<string> ApprovedFolders { get; init; } = [];

    public SyncQuarantineModel Quarantine { get; init; } = SyncQuarantineModel.Empty;

    public IReadOnlyDictionary<string, string> PendingUrls { get; init; } = new Dictionary<string, string>();

    public IReadOnlyList<SyncDeviceNoticeModel> DeviceNotices { get; init; } = [];

    public IReadOnlyList<SyncAlertModel> Alerts { get; init; } = [];

    public SyncDisconnectReason? DisconnectReason { get; init; }

    public static string CleanDeviceName(string? name)
    {
        var cleaned = SyncText.Clean(name, MaxDeviceNameLength);
        return cleaned.Length == 0 ? FallbackDeviceName : cleaned;
    }

    public SyncAcceptedModel? AcceptedFor(SyncCategory category) => Accepted.GetValueOrDefault(SyncCategories.Id(category));

    public long MinimumFor(SyncCategory category) => Minimum.GetValueOrDefault(SyncCategories.Id(category));

    public bool HasGenesis() => SyncHex.IsHash(Genesis);

    public SyncSettingsModel WithAccepted(SyncCategory category, SyncAcceptedModel accepted) =>
        HasGenesis()
            ? this with { Accepted = new Dictionary<string, SyncAcceptedModel>(Accepted) { [SyncCategories.Id(category)] = accepted } }
            : throw new InvalidOperationException(MissingGenesisMessage);

    public SyncSettingsModel WithGenesis(string genesis) =>
        string.Equals(Genesis, genesis, StringComparison.OrdinalIgnoreCase)
            ? this
            : this with
            {
                Genesis = genesis,
                Accepted = new Dictionary<string, SyncAcceptedModel>(),
                Minimum = new Dictionary<string, long>(),
                DeviceNotices = []
            };

    public SyncSettingsModel Normalized()
    {
        var genesis = HasGenesis() ? Genesis : null;
        return this with
        {
            Mode = Enum.IsDefined(Mode) ? Mode : SyncMode.Manual,
            Categories = Categories ?? SyncCategoriesModel.Default,
            DeviceName = CleanDeviceName(DeviceName),
            Account = Account?.Normalized(),
            Genesis = genesis,
            Accepted = genesis is null ? new Dictionary<string, SyncAcceptedModel>() : NormalizedAccepted(Accepted),
            Minimum = genesis is null ? new Dictionary<string, long>() : NormalizedMinimum(Minimum),
            AcceptedUrls = Bounded(AcceptedUrls, MaxUrlLength, MaxAcceptedUrls, StringComparer.Ordinal),
            ApprovedFolders = Bounded(ApprovedFolders, MaxFolderLength, MaxApprovedFolders, StringComparer.OrdinalIgnoreCase),
            Quarantine = (Quarantine ?? SyncQuarantineModel.Empty).Normalized(),
            PendingUrls = NormalizedPendingUrls(PendingUrls),
            DeviceNotices = NormalizedDeviceNotices(DeviceNotices),
            Alerts = (Alerts ?? []).Where(alert => alert is not null && alert.IsValid()).TakeLast(MaxAlerts).ToList(),
            DisconnectReason = DisconnectReason is { } reason && Enum.IsDefined(reason) ? reason : null
        };
    }

    private static Dictionary<string, SyncAcceptedModel> NormalizedAccepted(IReadOnlyDictionary<string, SyncAcceptedModel>? accepted) =>
        (accepted ?? new Dictionary<string, SyncAcceptedModel>())
            .Where(pair => SyncCategories.TryParse(pair.Key, out _) && pair.Value is not null && pair.Value.IsValid())
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    private static Dictionary<string, long> NormalizedMinimum(IReadOnlyDictionary<string, long>? minimum) =>
        (minimum ?? new Dictionary<string, long>())
            .Where(pair => SyncCategories.TryParse(pair.Key, out _) && SyncAcceptedModel.IsValidVersion(pair.Value))
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.Ordinal);

    private static Dictionary<string, string> NormalizedPendingUrls(IReadOnlyDictionary<string, string>? pendingUrls) =>
        (pendingUrls ?? new Dictionary<string, string>())
            .Where(pair => SessionIds.IsValid(pair.Key) && IsBoundedText(pair.Value, MaxUrlLength))
            .DistinctBy(pair => pair.Key, StringComparer.OrdinalIgnoreCase)
            .TakeLast(MaxPendingUrls)
            .ToDictionary(pair => pair.Key, pair => pair.Value, StringComparer.OrdinalIgnoreCase);

    private static List<SyncDeviceNoticeModel> NormalizedDeviceNotices(IReadOnlyList<SyncDeviceNoticeModel>? notices) =>
        (notices ?? [])
            .Where(notice => notice is not null && notice.IsValid())
            .Select(notice => notice with { Name = CleanDeviceName(notice.Name) })
            .DistinctBy(notice => notice.Id, StringComparer.OrdinalIgnoreCase)
            .TakeLast(MaxDeviceNotices)
            .ToList();

    private static List<string> Bounded(IReadOnlyList<string>? values, int maxLength, int maxCount, StringComparer comparer) =>
        (values ?? [])
            .Where(value => IsBoundedText(value, maxLength))
            .Distinct(comparer)
            .TakeLast(maxCount)
            .ToList();

    private static bool IsBoundedText(string? value, int maxLength) =>
        !string.IsNullOrWhiteSpace(value) && value.Length <= maxLength && !value.Any(char.IsControl);
}
