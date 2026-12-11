namespace Tily.Core.Sync;

public static class SyncCoordinatorMessages
{
    public const string ApplyReason = "Avant l'application d'une configuration reçue";
    public const string RestoreReason = "Avant la restauration d'une configuration";
    public const string LocalSessionUnreadable = "Session locale illisible : la session, les adresses, les notes et le texte ne sont pas synchronisés.";
    public const string OutdatedPreview = "Cet aperçu n'est plus à jour : récupérez à nouveau.";
    public const string LocalSessionChanged = "La session a changé depuis l'aperçu : récupérez à nouveau.";
    public const string MissingGenesis = "Registre de synchronisation non vérifié : récupérez à nouveau.";
    public const string BackupWithoutSession = "Cette sauvegarde ne contient pas de session : seuls les réglages sont restaurés.";
    public const string BackupTextOmitted = "Une partie du texte des panes n'avait pas été sauvegardée.";
    public const string InvalidFolder = "Dossier refusé : indiquez un chemin local complet (X:\\…).";
    public const string UnknownDevice = "PC inconnu";
    public const string UpToDate = "Ce PC est déjà à jour avec le Drive.";
    public const string MergeUnavailable = "L'ajout des workspaces reçus n'est pas possible pour cet aperçu : récupérez à nouveau.";
    public const string FetchSessionFirst = "Récupérez d'abord la session la plus récente pour envoyer les adresses, notes ou texte.";

    public static string Refused(SyncCategory category, string reason) => $"{LabelOf(category)} : {reason}";

    public static string LabelOf(SyncCategory category) => category switch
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
