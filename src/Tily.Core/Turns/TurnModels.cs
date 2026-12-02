namespace Tily.Core.Turns;

public sealed record TurnFileModel(string Path, string Status, int Added, int Removed);

public sealed class AgentTurnModel
{
    public string Id { get; set; } = string.Empty;
    public string Pane { get; set; } = string.Empty;
    public string? Origin { get; set; }
    public int Number { get; set; }
    public DateTime StartedAtUtc { get; set; }
    public DateTime? EndedAtUtc { get; set; }
    public string Before { get; set; } = string.Empty;
    public string? After { get; set; }
    public string? Redo { get; set; }
    public bool Undone { get; set; }
    public string? Summary { get; set; }
    public List<TurnFileModel> Files { get; set; } = [];
}

public sealed class TurnException(string message) : Exception(message);
