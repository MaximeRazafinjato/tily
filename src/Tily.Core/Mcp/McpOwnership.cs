using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Mcp;

public sealed class McpOwnership
{
    public const int MaxEntriesPerCaller = 2000;
    private const string TabPlacement = "tab";

    private readonly Dictionary<string, List<OwnedElement>> _byCaller = new(StringComparer.Ordinal);
    private readonly object _lock = new();

    public void Record(string tool, string? caller, JsonElement? result)
    {
        if (!SessionIds.IsValid(caller) || result is not { ValueKind: JsonValueKind.Object } created)
        {
            return;
        }

        var elements = CreatedBy(tool, created).Where(element => SessionIds.IsValid(element.Id)).ToList();
        if (elements.Count == 0)
        {
            return;
        }

        lock (_lock)
        {
            if (!_byCaller.TryGetValue(caller!, out var owned))
            {
                owned = [];
                _byCaller[caller!] = owned;
            }

            foreach (var element in elements.Where(element => !owned.Contains(element)))
            {
                owned.Add(element);
            }

            if (owned.Count > MaxEntriesPerCaller)
            {
                owned.RemoveRange(0, owned.Count - MaxEntriesPerCaller);
            }
        }
    }

    public McpOwnedModel Of(string? caller)
    {
        if (caller is null)
        {
            return McpOwnedModel.Empty;
        }

        lock (_lock)
        {
            return _byCaller.TryGetValue(caller, out var owned)
                ? new McpOwnedModel(IdsOf(owned, OwnedKind.Pane), IdsOf(owned, OwnedKind.Tab))
                : McpOwnedModel.Empty;
        }
    }

    private static List<string> IdsOf(List<OwnedElement> owned, OwnedKind kind) =>
        owned.Where(element => element.Kind == kind).Select(element => element.Id).ToList();

    private static IEnumerable<OwnedElement> CreatedBy(string tool, JsonElement result) => tool switch
    {
        McpActions.OpenWorkspace or McpActions.NewTab => [Tab(IdOf(result, "tab")), Pane(IdOf(result, "pane"))],
        McpActions.Split => [Pane(IdOf(result, "pane"))],
        McpBrowser.Open => [Pane(TextOf(result, "pane")), Tab(TextOf(result, "placement") == TabPlacement ? TextOf(result, "tab") : null)],
        McpWorktrees.Create => [Tab(IdOf(result, "tab")), Pane(TextOf(result, "pane")), Pane(TextOf(result, "installPane"))],
        _ => []
    };

    private static OwnedElement Pane(string? id) => new(OwnedKind.Pane, id ?? string.Empty);

    private static OwnedElement Tab(string? id) => new(OwnedKind.Tab, id ?? string.Empty);

    private static string? IdOf(JsonElement result, string property) =>
        result.TryGetProperty(property, out var element) && element.ValueKind == JsonValueKind.Object ? TextOf(element, "id") : null;

    private static string? TextOf(JsonElement element, string property) =>
        element.TryGetProperty(property, out var value) && value.ValueKind == JsonValueKind.String ? value.GetString() : null;

    private enum OwnedKind
    {
        Pane,
        Tab
    }

    private sealed record OwnedElement(OwnedKind Kind, string Id);
}
