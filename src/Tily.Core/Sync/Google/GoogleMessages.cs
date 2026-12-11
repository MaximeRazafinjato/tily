namespace Tily.Core.Sync.Google;

public static class GoogleMessages
{
    public const string Unreachable = "Impossible de joindre Google : vérifiez la connexion Internet.";
    public const string NoResponse = "Google ne répond pas : réessayez plus tard.";
    public const string LoopbackFailed = "L'écoute locale de la connexion Google a échoué : relancez la connexion depuis Tily.";
    public const string ConnectionExpired = "Connexion Google expirée : relancez-la depuis Tily.";
    public const string ClientRefused = "Google refuse l'identifiant de cette version de Tily.";
    public const string ScopeRefused = "Google n'a pas accordé le seul accès demandé (dossier caché de Tily sur le Drive) : connexion refusée.";
    public const string MissingRefreshToken = "Google n'a pas fourni d'accès durable : reconnectez-vous.";
    public const string InvalidResponse = "Réponse de Google illisible : réessayez plus tard.";
    public const string Unauthorized = "Google a refusé l'accès de ce PC au Drive : reconnectez-le.";
    public const string Forbidden = "Google refuse l'accès au Drive (quota ou droits) : réessayez plus tard.";
    public const string NotFound = "Dossier de synchronisation introuvable sur le Drive.";
    public const string TooManyRequests = "Google limite le nombre de requêtes : réessayez dans quelques minutes.";
    public const string ServerError = "Google Drive est momentanément indisponible : réessayez plus tard.";
    public const string Unexpected = "Google a répondu de façon inattendue : réessayez plus tard.";
    public const string RevokeFailed = "La révocation de l'accès Google a échoué : réessayez plus tard.";
}
