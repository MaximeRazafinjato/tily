using System.Globalization;
using Tily.Core.Session;

namespace Tily.Core.Sync.Local;

public static class SyncRecoveryKeyFile
{
    public const string SuggestedName = "Tily - clé de secours";
    public const string NetworkFolder = "Choisissez un dossier de ce PC : la clé de secours ne s'enregistre pas sur un partage réseau.";
    public const string WriteFailed = "La clé de secours n'a pas pu être enregistrée : choisissez un autre dossier, ou copiez-la.";

    private const string LineBreak = "\r\n";
    private const string NetworkPrefix = @"\\";
    private const string AlternateNetworkPrefix = "//";
    private const string TemporarySuffix = ".tmp";
    private static readonly CultureInfo French = CultureInfo.GetCultureInfo("fr-FR");

    public static string Saved(string path) => $"Clé de secours enregistrée dans « {path} ».";

    public static string Content(string recoveryKey, string deviceName, DateTimeOffset createdAt)
    {
        var device = string.IsNullOrWhiteSpace(deviceName) ? Environment.MachineName : deviceName;
        string[] lines =
        [
            "Tily - clé de secours de la synchronisation",
            string.Empty,
            recoveryKey,
            string.Empty,
            $"Créée le {createdAt.ToString("d MMMM yyyy 'à' HH:mm", French)} sur le PC « {device} ».",
            string.Empty,
            "Si vous perdez tous vos PC : installez Tily, connectez le même compte Google dans Paramètres > Synchronisation, puis saisissez cette clé dans « Clé de secours ».",
            "Rangez ce fichier hors de vos PC (clé USB, coffre de mots de passe) : il donne accès à votre configuration synchronisée.",
        ];
        return string.Join(LineBreak, lines) + LineBreak;
    }

    public static void Write(string path, string content)
    {
        if (IsNetwork(path))
        {
            throw new SyncException(NetworkFolder);
        }

        if (!Path.IsPathFullyQualified(path))
        {
            throw new SyncException(WriteFailed);
        }

        try
        {
            AtomicFile.Write(path, content);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            DeleteTemporary(path);
            throw new SyncException(WriteFailed);
        }
    }

    public static bool IsNetwork(string path)
    {
        if (path.StartsWith(NetworkPrefix, StringComparison.Ordinal) || path.StartsWith(AlternateNetworkPrefix, StringComparison.Ordinal))
        {
            return true;
        }

        try
        {
            return Path.GetPathRoot(path) is { Length: > 0 } root && new DriveInfo(root).DriveType == DriveType.Network;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }

    private static void DeleteTemporary(string path)
    {
        try
        {
            File.Delete(path + TemporarySuffix);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
        }
    }
}
