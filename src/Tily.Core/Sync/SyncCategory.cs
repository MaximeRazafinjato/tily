namespace Tily.Core.Sync;

public enum SyncCategory
{
    Preferences = 1,
    Shortcuts = 2,
    Session = 3,
    Addresses = 4,
    Notes = 5,
    Text = 6
}

public static class SyncCategories
{
    private const int Kibibyte = 1024;
    private const int Mebibyte = 1024 * Kibibyte;

    public static readonly IReadOnlyList<SyncCategory> All =
    [
        SyncCategory.Preferences,
        SyncCategory.Shortcuts,
        SyncCategory.Session,
        SyncCategory.Addresses,
        SyncCategory.Notes,
        SyncCategory.Text
    ];

    public static string Id(SyncCategory category) => category switch
    {
        SyncCategory.Preferences => "preferences",
        SyncCategory.Shortcuts => "shortcuts",
        SyncCategory.Session => "session",
        SyncCategory.Addresses => "addresses",
        SyncCategory.Notes => "notes",
        SyncCategory.Text => "text",
        _ => throw Unknown(category)
    };

    public static bool TryParse(string? id, out SyncCategory category)
    {
        foreach (var candidate in All)
        {
            if (string.Equals(Id(candidate), id, StringComparison.Ordinal))
            {
                category = candidate;
                return true;
            }
        }

        category = default;
        return false;
    }

    public static bool DependsOnSession(SyncCategory category) =>
        category is SyncCategory.Addresses or SyncCategory.Notes or SyncCategory.Text;

    public static int MaxPayloadBytes(SyncCategory category) => category switch
    {
        SyncCategory.Preferences => 256 * Kibibyte,
        SyncCategory.Shortcuts => 256 * Kibibyte,
        SyncCategory.Session => 2 * Mebibyte,
        SyncCategory.Addresses => 256 * Kibibyte,
        SyncCategory.Notes => 8 * Mebibyte,
        SyncCategory.Text => 32 * Mebibyte,
        _ => throw Unknown(category)
    };

    private static ArgumentOutOfRangeException Unknown(SyncCategory category) =>
        new(nameof(category), category, "Catégorie de synchronisation inconnue.");
}

public class SyncException(string message) : Exception(message);

public sealed class SyncAccessRevokedException() : SyncException(SyncMessages.AccessRevoked);
