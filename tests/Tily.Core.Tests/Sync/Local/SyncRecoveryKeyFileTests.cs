using Tily.Core.Sync;
using Tily.Core.Sync.Local;
using Xunit;

namespace Tily.Core.Tests.Sync.Local;

public sealed class SyncRecoveryKeyFileTests : IDisposable
{
    private const string RecoveryKey = "ABCD-EFGH-JKMN-PQRS-TVWX-YZ01-2345-6789-ABCD-EFGH-JKMN-PQRS-TVWX-YZ01";

    private static readonly DateTimeOffset CreatedAt = new(2026, 12, 11, 14, 32, 0, TimeSpan.FromHours(1));

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "tily-tests-" + Guid.NewGuid().ToString("N"), "dossier accentué é");

    public SyncRecoveryKeyFileTests() => Directory.CreateDirectory(_directory);

    [Fact]
    public void Content_WhenBuilt_ThenHoldsTitleKeyDateDeviceAndRestoration()
    {
        var content = SyncRecoveryKeyFile.Content(RecoveryKey, "Bureau", CreatedAt);

        Assert.Equal(
            [
                "Tily - clé de secours de la synchronisation",
                string.Empty,
                RecoveryKey,
                string.Empty,
                "Créée le 11 décembre 2026 à 14:32 sur le PC « Bureau ».",
                string.Empty,
                "Si vous perdez tous vos PC : installez Tily, connectez le même compte Google dans Paramètres > Synchronisation, puis saisissez cette clé dans « Clé de secours ».",
                "Rangez ce fichier hors de vos PC (clé USB, coffre de mots de passe) : il donne accès à votre configuration synchronisée.",
                string.Empty,
            ],
            content.Split("\r\n"));
    }

    [Fact]
    public void Content_WhenDeviceNameBlank_ThenUsesWindowsName()
    {
        var content = SyncRecoveryKeyFile.Content(RecoveryKey, " ", CreatedAt);

        Assert.Contains($"sur le PC « {Environment.MachineName} ».", content, StringComparison.Ordinal);
    }

    [Fact]
    public void Write_WhenLocalFolder_ThenWritesUtf8WithoutTemporaryFile()
    {
        var path = Path.Combine(_directory, SyncRecoveryKeyFile.SuggestedName + ".txt");
        var content = SyncRecoveryKeyFile.Content(RecoveryKey, "Bureau", CreatedAt);

        SyncRecoveryKeyFile.Write(path, content);

        Assert.Equal((content, false), (File.ReadAllText(path), File.Exists(path + ".tmp")));
    }

    [Fact]
    public void Write_WhenFileExists_ThenReplacesIt()
    {
        var path = Path.Combine(_directory, "clé.txt");
        File.WriteAllText(path, "ancien contenu plus long que le nouveau");

        SyncRecoveryKeyFile.Write(path, RecoveryKey);

        Assert.Equal(RecoveryKey, File.ReadAllText(path));
    }

    [Theory]
    [InlineData(@"\\serveur\partage\clé.txt")]
    [InlineData(@"\\?\UNC\serveur\partage\clé.txt")]
    [InlineData("//serveur/partage/clé.txt")]
    public void Write_WhenNetworkPath_ThenRefusedInFrench(string path)
    {
        var exception = Assert.Throws<SyncException>(() => SyncRecoveryKeyFile.Write(path, RecoveryKey));

        Assert.Equal(SyncRecoveryKeyFile.NetworkFolder, exception.Message);
    }

    [Fact]
    public void Write_WhenRelativePath_ThenRefusedWithoutWriting()
    {
        var exception = Assert.Throws<SyncException>(() => SyncRecoveryKeyFile.Write("clé-relative.txt", RecoveryKey));

        Assert.Equal((SyncRecoveryKeyFile.WriteFailed, false), (exception.Message, File.Exists("clé-relative.txt")));
    }

    [Fact]
    public void Write_WhenFolderMissing_ThenRefusedWithoutTemporaryFile()
    {
        var path = Path.Combine(_directory, "absent", "clé.txt");

        var exception = Assert.Throws<SyncException>(() => SyncRecoveryKeyFile.Write(path, RecoveryKey));

        Assert.Equal((SyncRecoveryKeyFile.WriteFailed, false), (exception.Message, File.Exists(path + ".tmp")));
    }

    [Fact]
    public void Write_WhenTargetIsReadOnly_ThenRefusedAndTemporaryFileDeleted()
    {
        var path = Path.Combine(_directory, "lecture-seule.txt");
        File.WriteAllText(path, "existant");
        File.SetAttributes(path, FileAttributes.ReadOnly);

        var exception = Assert.Throws<SyncException>(() => SyncRecoveryKeyFile.Write(path, RecoveryKey));

        Assert.Equal((SyncRecoveryKeyFile.WriteFailed, false, "existant"), (exception.Message, File.Exists(path + ".tmp"), File.ReadAllText(path)));
    }

    [Fact]
    public void IsNetwork_WhenLocalDrive_ThenFalse()
    {
        var network = SyncRecoveryKeyFile.IsNetwork(Path.Combine(_directory, "clé.txt"));

        Assert.False(network);
    }

    public void Dispose()
    {
        var root = Path.GetDirectoryName(_directory)!;
        foreach (var file in Directory.EnumerateFiles(root, "*", SearchOption.AllDirectories))
        {
            File.SetAttributes(file, FileAttributes.Normal);
        }

        Directory.Delete(root, true);
    }
}
