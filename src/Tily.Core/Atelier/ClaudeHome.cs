namespace Tily.Core.Atelier;

public static class ClaudeHome
{
    public const string ConfigDirectoryVariable = "CLAUDE_CONFIG_DIR";

    public static string Directory() => Configured() ?? Path.Combine(UserProfile(), ".claude");

    public static string ConfigFile() => Configured() is { } configured ? Path.Combine(configured, ".claude.json") : Path.Combine(UserProfile(), ".claude.json");

    private static string? Configured() =>
        Environment.GetEnvironmentVariable(ConfigDirectoryVariable) is { } value && !string.IsNullOrWhiteSpace(value) && Path.IsPathRooted(value.Trim()) ? value.Trim() : null;

    private static string UserProfile() => Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
}
