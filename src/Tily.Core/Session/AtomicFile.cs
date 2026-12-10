using System.Text;

namespace Tily.Core.Session;

public static class AtomicFile
{
    public static void Write(string filePath, string content) =>
        Write(filePath, new UTF8Encoding(false).GetBytes(content));

    public static void Write(string filePath, byte[] content)
    {
        var temporaryPath = filePath + ".tmp";
        using (var stream = new FileStream(temporaryPath, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            stream.Write(content);
            stream.Flush(true);
        }

        File.Move(temporaryPath, filePath, true);
    }
}
