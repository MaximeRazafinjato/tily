using System.Globalization;
using System.Text.Json;
using Tily.Core.Agents;
using Tily.Core.Git;
using Tily.Core.Session;
using Tily.Core.Settings;
using Tily.Core.Shortcuts;

namespace Tily.Core.Sync.Local;

public sealed class SyncBackupStore
{
    public const int Kept = 10;
    public const long MaxTextBytes = 64L * 1024 * 1024;
    public const string DirectoryName = "backups";
    public const string ManifestFileName = "backup.json";
    public const string SessionFileName = "session.json";
    public const int MaxReasonLength = 200;
    private const string IdFormat = "yyyyMMdd-HHmmss-fff";
    private const string StagingSuffix = ".tmp";
    private const string TextExtension = ".txt";

    public static readonly IReadOnlyList<string> SettingsFileNames =
    [
        AppearanceSettingsRepository.FileName,
        NotificationSettingsRepository.FileName,
        GitSettingsRepository.FileName,
        ShortcutSettingsRepository.FileName
    ];

    private readonly string _dataDirectory;
    private readonly TimeProvider _time;
    private readonly long _maxTextBytes;

    public SyncBackupStore(string dataDirectory, TimeProvider? time = null, long maxTextBytes = MaxTextBytes)
    {
        _dataDirectory = dataDirectory;
        _time = time ?? TimeProvider.System;
        _maxTextBytes = maxTextBytes;
        DirectoryPath = Path.Combine(SyncLocalDirectory.Of(dataDirectory), DirectoryName);
    }

    public string DirectoryPath { get; }

    public static bool IsValidId(string? id) =>
        id is { Length: 19 } && DateTime.TryParseExact(id, IdFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out _);

    public SyncBackupModel Create(string reason, IReadOnlyCollection<SyncCategory> categories, SyncQuarantineModel quarantine)
    {
        Directory.CreateDirectory(DirectoryPath);
        var at = _time.GetLocalNow();
        var id = FreeIdFrom(at);
        var staging = Path.Combine(DirectoryPath, id + StagingSuffix);
        if (Directory.Exists(staging))
        {
            Directory.Delete(staging, true);
        }

        Directory.CreateDirectory(staging);
        foreach (var fileName in SettingsFileNames.Append(SessionFileName))
        {
            var source = Path.Combine(_dataDirectory, fileName);
            if (File.Exists(source))
            {
                File.Copy(source, Path.Combine(staging, fileName));
            }
        }

        var backup = new SyncBackupModel(id, at, SyncText.Clean(reason, MaxReasonLength), categories.Distinct().Order().ToList(), CopyText(staging));
        var savedSession = ReadSession(Path.Combine(staging, SessionFileName));
        var savedQuarantine = savedSession is null ? SyncQuarantineModel.Empty : quarantine.Normalized().Within(savedSession);
        AtomicFile.Write(Path.Combine(staging, ManifestFileName), JsonSerializer.Serialize(BackupManifestModel.From(backup, savedQuarantine), SessionRepository.JsonOptions));
        Directory.Move(staging, Path.Combine(DirectoryPath, id));
        Purge();
        return backup;
    }

    public IReadOnlyList<SyncBackupModel> List() =>
        BackupDirectories()
            .Select(directory => ReadManifest(directory.Name)?.ToBackup(directory.Name))
            .OfType<SyncBackupModel>()
            .ToList();

    public SyncBackupContentModel Read(string id)
    {
        var manifest = IsValidId(id) ? ReadManifest(id) : null;
        var backup = manifest?.ToBackup(id) ?? throw new SyncException("Configuration sauvegardée introuvable.");
        var directory = Path.Combine(DirectoryPath, id);
        var settingsFiles = SettingsFileNames
            .Where(fileName => File.Exists(Path.Combine(directory, fileName)))
            .ToDictionary(fileName => fileName, fileName => File.ReadAllBytes(Path.Combine(directory, fileName)), StringComparer.Ordinal);
        var quarantine = (manifest.Quarantine ?? SyncQuarantineModel.Empty).Normalized();
        return new SyncBackupContentModel(backup, settingsFiles, ReadSession(Path.Combine(directory, SessionFileName)), ReadText(Path.Combine(directory, PaneTextRepository.DirectoryName)), quarantine);
    }

    private string FreeIdFrom(DateTimeOffset at)
    {
        var id = at.ToString(IdFormat, CultureInfo.InvariantCulture);
        var newest = BackupDirectories().Select(directory => directory.Name).FirstOrDefault();
        return newest is not null && string.CompareOrdinal(id, newest) <= 0
            ? DateTime.ParseExact(newest, IdFormat, CultureInfo.InvariantCulture).AddMilliseconds(1).ToString(IdFormat, CultureInfo.InvariantCulture)
            : id;
    }

    private bool CopyText(string staging)
    {
        var source = new DirectoryInfo(Path.Combine(_dataDirectory, PaneTextRepository.DirectoryName));
        if (!source.Exists)
        {
            return false;
        }

        var target = Directory.CreateDirectory(Path.Combine(staging, PaneTextRepository.DirectoryName));
        var omitted = false;
        long total = 0;
        foreach (var file in PaneTextFiles(source).OrderByDescending(file => file.LastWriteTimeUtc))
        {
            if (total + file.Length > _maxTextBytes)
            {
                omitted = true;
                continue;
            }

            try
            {
                file.CopyTo(Path.Combine(target.FullName, file.Name));
            }
            catch (Exception exception) when (exception is FileNotFoundException or DirectoryNotFoundException)
            {
                continue;
            }

            total += file.Length;
        }

        return omitted;
    }

    private void Purge()
    {
        foreach (var directory in BackupDirectories().Skip(Kept))
        {
            directory.Delete(true);
        }

        foreach (var staging in new DirectoryInfo(DirectoryPath).EnumerateDirectories("*" + StagingSuffix))
        {
            staging.Delete(true);
        }
    }

    private IEnumerable<DirectoryInfo> BackupDirectories()
    {
        var root = new DirectoryInfo(DirectoryPath);
        return root.Exists
            ? root.EnumerateDirectories().Where(directory => IsValidId(directory.Name)).OrderByDescending(directory => directory.Name, StringComparer.Ordinal)
            : [];
    }

    private BackupManifestModel? ReadManifest(string id)
    {
        try
        {
            var path = Path.Combine(DirectoryPath, id, ManifestFileName);
            return File.Exists(path) ? JsonSerializer.Deserialize<BackupManifestModel>(File.ReadAllText(path), SessionRepository.JsonOptions) : null;
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static SessionModel? ReadSession(string path)
    {
        try
        {
            var session = File.Exists(path) ? JsonSerializer.Deserialize<SessionModel>(File.ReadAllText(path), SessionRepository.JsonOptions) : null;
            return session is not null && SessionValidator.Validate(session).IsValid ? session : null;
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static Dictionary<string, string> ReadText(string directory)
    {
        var source = new DirectoryInfo(directory);
        return source.Exists
            ? PaneTextFiles(source).ToDictionary(file => Path.GetFileNameWithoutExtension(file.Name), file => File.ReadAllText(file.FullName), StringComparer.OrdinalIgnoreCase)
            : new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    }

    private static IEnumerable<FileInfo> PaneTextFiles(DirectoryInfo directory) =>
        directory.EnumerateFiles("*" + TextExtension)
            .Where(file => file.Extension.Equals(TextExtension, StringComparison.OrdinalIgnoreCase) && SessionIds.IsValid(Path.GetFileNameWithoutExtension(file.Name)));

    private sealed record BackupManifestModel(string Id, DateTimeOffset At, string Reason, IReadOnlyList<string> Categories, bool TextOmitted, SyncQuarantineModel? Quarantine)
    {
        public static BackupManifestModel From(SyncBackupModel backup, SyncQuarantineModel quarantine) =>
            new(backup.Id, backup.At, backup.Reason, backup.Categories.Select(SyncCategories.Id).ToList(), backup.TextOmitted, quarantine);

        public SyncBackupModel? ToBackup(string id)
        {
            if (!string.Equals(Id, id, StringComparison.Ordinal) || Reason is null || Categories is null)
            {
                return null;
            }

            var categories = new List<SyncCategory>();
            foreach (var category in Categories)
            {
                if (!SyncCategories.TryParse(category, out var parsed))
                {
                    return null;
                }

                categories.Add(parsed);
            }

            return new SyncBackupModel(Id, At, Reason, categories, TextOmitted);
        }
    }
}
