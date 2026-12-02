using System.Text.RegularExpressions;

namespace Tily.Core.Captures;

public static partial class CaptureFiles
{
    public const string FolderName = "captures";
    public const int MaxPerTask = 20;
    public const int MaxSourceChars = 200;

    public static bool IsName(string? name) => name is not null && Name().IsMatch(name);

    public static byte[] Read(string dataDirectory, string? name)
    {
        if (!IsName(name))
        {
            throw new InvalidOperationException("Nom de capture invalide.");
        }

        var path = Path.Combine(dataDirectory, FolderName, name!);
        return File.Exists(path) ? File.ReadAllBytes(path) : throw new FileNotFoundException("Cette capture n’existe plus dans les données de Tily.");
    }

    [GeneratedRegex(@"^capture-\d{8}-\d{6}-\d{3}\.png$")]
    private static partial Regex Name();
}
