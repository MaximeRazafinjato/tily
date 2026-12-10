namespace Tily.Core.Mcp;

public sealed record McpOwnedModel(IReadOnlyList<string> Panes, IReadOnlyList<string> Tabs)
{
    public static McpOwnedModel Empty { get; } = new([], []);
}
