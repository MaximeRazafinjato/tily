using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Team;

public sealed class TeamTrust
{
    public const string FileName = "equipe-confiance.json";

    private static readonly object Sync = new();
    private readonly string _path;

    public TeamTrust(string dataDirectory) => _path = Path.Combine(dataDirectory, FileName);

    public static IReadOnlyList<string> CommandsOf(TeamConfigModel config) =>
        [.. config.Worktrees.Install is { } install ? [install] : Array.Empty<string>(), .. config.Worktrees.AfterCreate, .. config.Startup.Tabs.Select(tab => tab.Command).OfType<string>()];

    public bool IsTrusted(string repository, TeamConfigModel config)
    {
        var commands = CommandsOf(config);
        return commands.Count == 0 || (Load().TryGetValue(Key(repository), out var fingerprint) && fingerprint == Fingerprint(commands));
    }

    public void Trust(string repository, TeamConfigModel config)
    {
        lock (Sync)
        {
            var entries = Load();
            entries[Key(repository)] = Fingerprint(CommandsOf(config));
            Directory.CreateDirectory(Path.GetDirectoryName(_path)!);
            AtomicFile.Write(_path, JsonSerializer.Serialize(entries, SessionRepository.JsonOptions));
        }
    }

    private Dictionary<string, string> Load()
    {
        lock (Sync)
        {
            try
            {
                return File.Exists(_path) && JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(_path)) is { } entries
                    ? new Dictionary<string, string>(entries, StringComparer.Ordinal)
                    : new Dictionary<string, string>(StringComparer.Ordinal);
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
            {
                return new Dictionary<string, string>(StringComparer.Ordinal);
            }
        }
    }

    private static string Key(string repository) => Path.GetFullPath(repository).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToLowerInvariant();

    private static string Fingerprint(IReadOnlyList<string> commands) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(string.Join("\n", commands))));
}
