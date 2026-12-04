using Tily.Core.Mcp;

namespace Tily.Core.Atelier;

public sealed class ClaudeConversations
{
    private readonly string _projects;

    public ClaudeConversations(string? projects = null)
    {
        _projects = projects ?? Path.Combine(ClaudeHome.Directory(), "projects");
    }

    public static string ResumeCommand(string sessionId) =>
        Guid.TryParseExact(sessionId, "D", out _) ? ClaudeCli.WithTily($"claude --resume {sessionId}") : throw new MissionException("Identifiant de conversation Claude invalide.");

    public bool Exists(string? sessionId) => TranscriptOf(sessionId) is not null;

    public string? TranscriptOf(string? sessionId)
    {
        if (!Guid.TryParseExact(sessionId, "D", out _) || !Directory.Exists(_projects))
        {
            return null;
        }

        try
        {
            return Directory.EnumerateDirectories(_projects).Select(project => Path.Combine(project, $"{sessionId}.jsonl")).FirstOrDefault(File.Exists);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }
}
