namespace Tily.Core.Sync;

public static class SyncMessages
{
    public const string Undecryptable = "Fichier de synchronisation illisible : il est refusé.";
    public const string BadSignature = "Signature invalide : fichier de synchronisation refusé.";
    public const string UnknownDevice = "Fichier signé par un PC inconnu : refusé.";
    public const string Rollback = "Retour arrière refusé : une version plus récente a déjà été acceptée.";
    public const string VersionJump = "Saut de version anormal : fichier de synchronisation refusé.";
    public const string ConcurrentVersion = "Version concurrente ignorée : récupérez puis renvoyez.";
    public const string TooLarge = "Fichier de synchronisation trop volumineux : il est refusé.";
    public const string Invalid = "Fichier de synchronisation invalide : il est refusé.";
    public const string NewerFormat = "Cette configuration vient d'une version plus récente de Tily : mettez Tily à jour.";
    public const string RegistryInconsistent = "Registre des PC incohérent : il est refusé.";
    public const string RegistryRollback = "Registre revenu en arrière : refusé.";
    public const string RegistryDiverged = "Registre divergent : un PC retiré tente peut-être de se maintenir. Vérifiez la liste des PC.";
    public const string MissingDataKey = "Le registre des PC dépend d'une clé de synchronisation que ce PC ne possède pas encore.";
    public const string RegistryChanged = "Le registre a changé pendant l'opération : réessayez.";
    public const string StaleKey = "Un PC envoie avec une ancienne clé : un PC retiré tente peut-être de se maintenir.";
    public const string WrongPassphrase = "Phrase secrète incorrecte.";
    public const string NoPassphrase = "Aucune phrase secrète n'est définie sur ce compte.";
    public const string ReusedPassphrase = "Cette phrase secrète a déjà servi : choisissez-en une autre.";
    public const string WrongRecoveryKey = "Clé de secours incorrecte.";
    public const string RecoveryKeyTypo = "Clé de secours mal recopiée : vérifiez les caractères.";
    public const string StaleRecoveryKey = "Cette clé de secours a été remplacée : utilisez la plus récente.";
    public const string StalePassphrase = "Cette phrase secrète a été remplacée : utilisez la plus récente.";
    public const string InvalidPairingCode = "Code d'appairage invalide.";
    public const string ExpiredPairingCode = "Code d'appairage expiré : générez-en un nouveau.";
    public const string AccessRevoked = "L'accès Google de ce PC a été révoqué : reconnectez-le.";
    public const string GoogleRefused = "Connexion Google refusée.";
    public const string DeviceRemoved = "Ce PC a été retiré de la synchronisation.";
    public const string KeysLost = "Les clés de ce PC sont illisibles : appairez-le à nouveau.";
    public const string RemoteMissing = "Les données de synchronisation ont disparu du Drive.";
    public const string DuplicateDeviceName = "Un PC synchronisé porte déjà ce nom : choisissez-en un autre.";
    public const string ChainFull = "Le registre de synchronisation est plein : repartez de zéro.";
    public const string Unavailable = "La synchronisation n'est pas disponible dans cette version de Tily (identifiant Google absent).";
}
