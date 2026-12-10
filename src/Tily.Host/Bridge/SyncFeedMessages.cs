namespace Tily.Host.Bridge;

public static class SyncFeedMessages
{
    public const string UntrustedSource = "Commande de synchronisation refusée : elle ne vient pas de l'interface de Tily.";
    public const string NotConnected = "Connectez d'abord ce PC à Google.";
    public const string NotReady = "La synchronisation de ce PC n'est pas prête.";
    public const string AlreadyPaired = "Ce PC est déjà synchronisé.";
    public const string InvalidValue = "Valeur de synchronisation invalide.";
    public const string Unexpected = "La synchronisation a échoué : réessayez.";
    public const string LocalFiles = "Les fichiers de synchronisation de ce PC sont inaccessibles.";
    public const string ApplyFailed = "La configuration reçue n'a pas pu être chargée : rien n'a été remplacé.";
    public const string SessionApplyFailed = "La session n'a pas pu être chargée : les préférences et raccourcis sont appliqués, restaurez la dernière sauvegarde pour les annuler.";
    public const string RescueFailed = "La sauvegarde n'a pas pu être restaurée : la configuration reçue est gardée.";
    public const string RescueWithoutSession = "Cette sauvegarde ne contient pas de session : la configuration reçue est gardée.";
    public const string FakeAccountName = "Drive local de test";

    public static string UnknownCommand(string type) => $"Commande de synchronisation inconnue : {type}";
}
