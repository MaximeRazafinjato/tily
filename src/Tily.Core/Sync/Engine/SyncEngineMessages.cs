namespace Tily.Core.Sync.Engine;

public static class SyncEngineMessages
{
    public const string NotPaired = "Ce PC n'est pas appairé à la synchronisation.";
    public const string AlreadyInitialized = "Une synchronisation existe déjà sur ce compte : appairez ce PC.";
    public const string NothingToJoin = "Aucune synchronisation n'existe sur ce compte.";
    public const string RemotePresent = "Le registre de synchronisation est toujours présent sur le Drive.";
    public const string InvalidDeviceName = "Nom de PC invalide : 1 à 64 caractères visibles.";
    public const string UnknownDevice = "Ce PC ne figure pas dans le registre de synchronisation.";
    public const string NoPairing = "Aucun appairage en cours.";
    public const string JoinExpired = "Vérification expirée : recommencez.";
    public const string JoinReviewOutdated = "La liste des PC a changé depuis votre vérification : vérifiez-la à nouveau.";
    public const string LocalStatePresent = "Ce PC garde déjà un état de synchronisation : republiez-le ou repartez de zéro.";

    public static string CategoryDeleted(SyncCategory category) =>
        $"Catégorie « {LabelOf(category)} » supprimée du Drive : renvoyez-la depuis un PC qui l'utilise.";

    private static string LabelOf(SyncCategory category) => category switch
    {
        SyncCategory.Preferences => "Préférences et apparence",
        SyncCategory.Shortcuts => "Raccourcis",
        SyncCategory.Session => "Session",
        SyncCategory.Addresses => "Adresses des panes navigateur",
        SyncCategory.Notes => "Notes",
        SyncCategory.Text => "Texte des panes",
        _ => SyncCategories.Id(category)
    };
}
