namespace Tily.Core.Atelier;

public sealed class ClaudeConversations
{
    private readonly string _projects;

    public ClaudeConversations(string? projects = null)
    {
        _projects = projects ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".claude", "projects");
    }

    public bool Exists(string? sessionId)
    {
        if (!Guid.TryParseExact(sessionId, "D", out _) || !Directory.Exists(_projects))
        {
            return false;
        }

        try
        {
            return Directory.EnumerateDirectories(_projects).Any(project => File.Exists(Path.Combine(project, $"{sessionId}.jsonl")));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
