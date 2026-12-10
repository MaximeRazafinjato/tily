namespace Tily.Core.Sync.Content;

public static class SyncEnums
{
    public static bool TryParse<T>(string? received, out T value) where T : struct, Enum
    {
        value = default;
        if (received is null)
        {
            return false;
        }

        var expected = SyncJson.Write(received);
        var matches = Enum.GetValues<T>().Where(candidate => SyncJson.Write(candidate).AsSpan().SequenceEqual(expected)).ToList();
        if (matches.Count != 1)
        {
            return false;
        }

        value = matches[0];
        return true;
    }

    public static string Name<T>(T value) where T : struct, Enum => SyncJson.Read<string>(SyncJson.Write(value));
}
