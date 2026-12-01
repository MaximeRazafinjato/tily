using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Review;

public sealed class ReviewStateRepository
{
    private const int KeyLength = 16;

    private static readonly object _sync = new();
    private readonly string _directory;

    public ReviewStateRepository(string dataDirectory) => _directory = Path.Combine(dataDirectory, "reviews");

    public ReviewStateModel Load(string root, string? branch)
    {
        lock (_sync)
        {
            var path = FilePath(root, branch);
            try
            {
                return File.Exists(path) && JsonSerializer.Deserialize<ReviewStateModel>(File.ReadAllText(path), SessionRepository.JsonOptions) is { } state
                    ? state with { Seen = new Dictionary<string, string>(state.Seen, StringComparer.Ordinal) }
                    : new ReviewStateModel(root, branch);
            }
            catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException or NotSupportedException)
            {
                return new ReviewStateModel(root, branch);
            }
        }
    }

    public void Save(ReviewStateModel state)
    {
        lock (_sync)
        {
            Directory.CreateDirectory(_directory);
            AtomicFile.Write(FilePath(state.Root, state.Branch), JsonSerializer.Serialize(state, SessionRepository.JsonOptions));
        }
    }

    public static string Key(string root, string? branch) =>
        Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes($"{root.ToLowerInvariant()}|{branch}")))[..KeyLength];

    private string FilePath(string root, string? branch) => Path.Combine(_directory, Key(root, branch) + ".json");
}
