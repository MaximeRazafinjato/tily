namespace Tily.Core.Sync.Local;

public sealed record SyncCategoriesModel
{
    public static readonly SyncCategoriesModel Default = new();

    public bool Preferences { get; init; } = true;

    public bool Shortcuts { get; init; } = true;

    public bool Session { get; init; } = true;

    public bool Addresses { get; init; }

    public bool Notes { get; init; }

    public bool Text { get; init; }

    public bool IsChecked(SyncCategory category) => category switch
    {
        SyncCategory.Preferences => Preferences,
        SyncCategory.Shortcuts => Shortcuts,
        SyncCategory.Session => Session,
        SyncCategory.Addresses => Addresses,
        SyncCategory.Notes => Notes,
        SyncCategory.Text => Text,
        _ => throw Unknown()
    };

    public bool Includes(SyncCategory category) =>
        IsChecked(category) && (Session || !SyncCategories.DependsOnSession(category));

    public IReadOnlyList<SyncCategory> Included() => SyncCategories.All.Where(Includes).ToList();

    public SyncCategoriesModel With(SyncCategory category, bool isChecked) => category switch
    {
        SyncCategory.Preferences => this with { Preferences = isChecked },
        SyncCategory.Shortcuts => this with { Shortcuts = isChecked },
        SyncCategory.Session => this with { Session = isChecked },
        SyncCategory.Addresses => this with { Addresses = isChecked },
        SyncCategory.Notes => this with { Notes = isChecked },
        SyncCategory.Text => this with { Text = isChecked },
        _ => throw Unknown()
    };

    private static ArgumentOutOfRangeException Unknown() => new(null, "Catégorie de synchronisation inconnue.");
}
