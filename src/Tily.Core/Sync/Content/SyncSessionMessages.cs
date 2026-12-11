namespace Tily.Core.Sync.Content;

public static class SyncSessionMessages
{
    public const string InvalidSession = "Session reçue invalide : elle est refusée.";
    public const string TooLargeSession = "Session reçue trop grande (16 panes par onglet, 64 panes et 8 navigateurs au plus) : elle est refusée.";
    public const string ExportTooLarge = "Session trop grande pour la synchronisation : 64 workspaces, 256 onglets, 16 panes par onglet, 64 panes et 8 navigateurs au plus.";
    public const string EmptySession = "Session vide : rien à synchroniser.";
    public const string InvalidAddresses = "Adresses reçues invalides : elles sont ignorées.";
    public const string InvalidNotes = "Notes reçues invalides : elles sont ignorées.";
    public const string InvalidText = "Texte des panes reçu invalide : il est ignoré.";
    public const string OtherVersionAddresses = "Adresses reçues pour une autre version de la session : elles sont ignorées.";
    public const string OtherVersionNotes = "Notes reçues pour une autre version de la session : elles sont ignorées.";
    public const string OtherVersionText = "Texte des panes reçu pour une autre version de la session : il est ignoré.";
    public const string MergeTooLarge = "Ajout impossible : avec vos workspaces, la session dépasserait les limites (16 panes par onglet, 64 panes, 8 navigateurs, 64 workspaces et 256 onglets au plus). Remplacez vos workspaces ou fermez-en d'abord.";
    public const string MergeInvalid = "Ajout impossible : la session obtenue serait invalide. Remplacez vos workspaces.";
    public const string NotesTooLong = "Des notes locales sans workspace correspondant sont trop longues pour être conservées : retrouvez-les dans la sauvegarde.";

    public static string RewrittenPaths(int count) =>
        count == 1 ? "1 dossier reçu remplacé par votre dossier personnel." : $"{count} dossiers reçus remplacés par votre dossier personnel.";

    public static string KeptNoteHeader(string name) => $"--- Note conservée de « {name} » ---";
}
