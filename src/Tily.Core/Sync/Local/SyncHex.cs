namespace Tily.Core.Sync.Local;

public static class SyncHex
{
    public const int IdLength = 32;
    public const int HashLength = 64;

    public static bool IsValid(string? value, int length) =>
        value is not null && value.Length == length && value.All(char.IsAsciiHexDigit);
}
