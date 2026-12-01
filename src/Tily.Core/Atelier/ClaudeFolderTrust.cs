using System.Text.Json;
using System.Text.Json.Nodes;
using Tily.Core.Session;

namespace Tily.Core.Atelier;

public sealed class ClaudeFolderTrust
{
    private const string ProjectsKey = "projects";
    private const string TrustKey = "hasTrustDialogAccepted";
    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true, Encoder = SessionRepository.JsonOptions.Encoder };

    private readonly string _configFile;
    private readonly string _home;

    public ClaudeFolderTrust(string? configFile = null, string? home = null)
    {
        _home = Key(home ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        _configFile = configFile ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude.json");
    }

    public bool IsTrusted(string folder)
    {
        var target = Key(folder);
        return Read()[ProjectsKey] is JsonObject projects
            && projects.Any(project => Key(project.Key) is var key && key != _home && Covers(key, target) && project.Value?[TrustKey] is JsonValue value && value.TryGetValue<bool>(out var trusted) && trusted);
    }

    public void Trust(string folder)
    {
        var key = Key(folder);
        if (key == _home || !Path.IsPathRooted(folder))
        {
            throw new MissionException($"Tily n’approuve pas ce dossier pour Claude Code : {folder}");
        }

        var root = Read();
        var projects = root[ProjectsKey] as JsonObject ?? new JsonObject();
        root[ProjectsKey] = projects;
        var existing = projects.FirstOrDefault(project => Key(project.Key) == key);
        var entry = existing.Value as JsonObject ?? new JsonObject();
        entry[TrustKey] = true;
        projects[existing.Key ?? key] = entry;
        Directory.CreateDirectory(Path.GetDirectoryName(_configFile)!);
        AtomicFile.Write(_configFile, root.ToJsonString(WriteOptions));
    }

    private static bool Covers(string ancestor, string folder) =>
        folder.Equals(ancestor, StringComparison.OrdinalIgnoreCase) || folder.StartsWith(ancestor + "/", StringComparison.OrdinalIgnoreCase);

    private static string Key(string folder) => Path.GetFullPath(folder.Trim()).Replace('\\', '/').TrimEnd('/');

    private JsonObject Read()
    {
        if (!File.Exists(_configFile))
        {
            return new JsonObject();
        }

        try
        {
            return JsonNode.Parse(File.ReadAllText(_configFile), null, ReadOptions) as JsonObject
                ?? throw new MissionException($"Le fichier {_configFile} ne contient pas un objet JSON.");
        }
        catch (JsonException exception)
        {
            throw new MissionException($"Le fichier {_configFile} est illisible : {exception.Message}");
        }
    }
}
