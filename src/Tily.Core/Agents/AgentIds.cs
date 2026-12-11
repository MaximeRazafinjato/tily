namespace Tily.Core.Agents;

public static class AgentIds
{
    public const int MaxLength = 128;

    public static bool IsValid(string? id) =>
        id is { Length: > 0 and <= MaxLength } && id.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');

    public static string Require(string? id) =>
        IsValid(id) ? id! : throw new InvalidOperationException("Identifiant de sous-agent invalide.");
}
