using System.Globalization;
using System.Text.Json;

namespace Tily.Core.Sync.Content;

public static class SyncPreviewChanges
{
    public const int MaxChanges = 200;
    public const int MaxShownLength = 200;

    public static (IReadOnlyList<SyncPreviewChangeModel> Changes, int Omitted) Between(byte[]? local, byte[]? received)
    {
        if (received is null)
        {
            return ([], 0);
        }

        var before = Flatten(local);
        var after = Flatten(received);
        var keys = after.Keys.Concat(before.Keys.Where(key => !after.ContainsKey(key))).ToList();
        var changes = keys
            .Where(key => before.GetValueOrDefault(key) != after.GetValueOrDefault(key))
            .Select(key => new SyncPreviewChangeModel(Shown(key)!, Shown(before.GetValueOrDefault(key)), Shown(after.GetValueOrDefault(key))))
            .ToList();
        return (changes.Take(MaxChanges).ToList(), Math.Max(0, changes.Count - MaxChanges));
    }

    private static string? Shown(string? text) => text is null ? null : SyncVisibleText.Of(text, MaxShownLength);

    private static Dictionary<string, string> Flatten(byte[]? json)
    {
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        if (json is null)
        {
            return values;
        }

        try
        {
            using var document = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = SyncJson.MaxDepth });
            Walk(document.RootElement, string.Empty, values);
        }
        catch (JsonException)
        {
            values.Clear();
        }

        return values;
    }

    private static void Walk(JsonElement element, string path, Dictionary<string, string> values)
    {
        switch (element.ValueKind)
        {
            case JsonValueKind.Object when element.EnumerateObject().Any():
                foreach (var property in element.EnumerateObject())
                {
                    Walk(property.Value, path.Length == 0 ? property.Name : $"{path}.{property.Name}", values);
                }

                break;
            case JsonValueKind.Array when element.GetArrayLength() > 0:
                var index = 0;
                foreach (var item in element.EnumerateArray())
                {
                    Walk(item, $"{path}[{index.ToString(CultureInfo.InvariantCulture)}]", values);
                    index++;
                }

                break;
            case JsonValueKind.String:
                values[path] = element.GetString()!;
                break;
            default:
                values[path] = element.GetRawText();
                break;
        }
    }
}
