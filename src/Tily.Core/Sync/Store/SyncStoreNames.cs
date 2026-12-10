namespace Tily.Core.Sync.Store;

public static class SyncStoreNames
{
    public const int Length = 32;

    public static bool IsValid(string? name) =>
        name is { Length: Length } && name.All(character => char.IsAsciiDigit(character) || character is >= 'a' and <= 'f');
}
