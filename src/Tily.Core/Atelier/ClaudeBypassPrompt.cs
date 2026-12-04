using System.Text.Json;
using System.Text.Json.Nodes;
using Tily.Core.Session;

namespace Tily.Core.Atelier;

public sealed class ClaudeBypassPrompt
{
    private const string SettingKey = "skipDangerousModePermissionPrompt";
    private static readonly JsonDocumentOptions ReadOptions = new() { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly JsonSerializerOptions WriteOptions = new() { WriteIndented = true, Encoder = SessionRepository.JsonOptions.Encoder };

    private readonly string _settingsFile;

    public ClaudeBypassPrompt(string? settingsFile = null) => _settingsFile = settingsFile ?? Path.Combine(ClaudeHome.Directory(), "settings.json");

    public bool IsSkipped()
    {
        try
        {
            return Read()[SettingKey] is JsonValue value && value.TryGetValue<bool>(out var skipped) && skipped;
        }
        catch (MissionException)
        {
            return false;
        }
    }

    public void Skip()
    {
        var root = Read();
        root[SettingKey] = true;
        Directory.CreateDirectory(Path.GetDirectoryName(_settingsFile)!);
        AtomicFile.Write(_settingsFile, root.ToJsonString(WriteOptions));
    }

    private JsonObject Read()
    {
        if (!File.Exists(_settingsFile))
        {
            return new JsonObject();
        }

        try
        {
            return JsonNode.Parse(File.ReadAllText(_settingsFile), null, ReadOptions) as JsonObject
                ?? throw new MissionException($"Le fichier {_settingsFile} ne contient pas un objet JSON : Tily ne le modifie pas.");
        }
        catch (JsonException exception)
        {
            throw new MissionException($"Le fichier {_settingsFile} est illisible, Tily ne le modifie pas : {exception.Message}");
        }
    }
}
