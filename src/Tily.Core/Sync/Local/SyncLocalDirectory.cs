namespace Tily.Core.Sync.Local;

public static class SyncLocalDirectory
{
    public const string Name = "sync";

    public static string Of(string dataDirectory) => Path.Combine(dataDirectory, Name);

    public static string FileIn(string dataDirectory, string fileName) => Path.Combine(Of(dataDirectory), fileName);
}
