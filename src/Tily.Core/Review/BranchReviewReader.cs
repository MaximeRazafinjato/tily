using System.Text.RegularExpressions;
using Tily.Core.Git;

namespace Tily.Core.Review;

public static partial class BranchReviewReader
{
    private const char Separator = '\0';
    private const char RawMarker = ':';
    private const string Binary = "-";
    private const string Deleted = "D";
    private static readonly string[] DiffOptions = ["--no-ext-diff", "--no-color", "--src-prefix=a/", "--dst-prefix=b/", "-U3", "-M"];

    public static IReadOnlyList<ReviewFileModel> Files(GitRepository repository, string from, string to, IReadOnlyDictionary<string, string> seen)
    {
        RequireObject(from);
        RequireObject(to);
        var raw = repository.Read("diff", "--raw", "-z", "-M", "--no-abbrev", "--no-ext-diff", from, to);
        var counts = Counts(repository.Read("diff", "--numstat", "-z", "-M", "--no-ext-diff", from, to));
        return Entries(raw)
            .Select(entry =>
            {
                var (added, removed, binary) = counts.GetValueOrDefault(entry.Path, (0, 0, false));
                return new ReviewFileModel(entry.Path, entry.OldPath, entry.Status, added, removed, binary, entry.Blob, seen.TryGetValue(entry.Path, out var blob) && blob == entry.Blob);
            })
            .OrderBy(file => file.Path, StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    public static GitDiffModel FileDiff(GitRepository repository, string from, string to, string path, string? oldPath)
    {
        RequireObject(from);
        RequireObject(to);
        var file = GitNames.RequireRelativePath(path);
        string[] paths = oldPath is null ? [file] : [GitNames.RequireRelativePath(oldPath), file];
        var raw = repository.Read(new GitRunOptionsModel(LiteralPaths: true), ["diff", .. DiffOptions, from, to, "--", .. paths]);
        return GitDiffParser.Parse(file, oldPath, raw);
    }

    public static string RequireObject(string? value) =>
        value is not null && ObjectId().IsMatch(value) ? value : throw new GitCommandException($"Identifiant d’objet Git invalide : « {value} ».", string.Empty);

    private sealed record RawEntry(string Path, string? OldPath, string Status, string Blob);

    private static IEnumerable<RawEntry> Entries(string raw)
    {
        var tokens = raw.Split(Separator);
        for (var index = 0; index < tokens.Length; index++)
        {
            if (!tokens[index].StartsWith(RawMarker))
            {
                continue;
            }

            var fields = tokens[index][1..].Split(' ');
            if (fields.Length < 5)
            {
                continue;
            }

            var status = fields[4][..1];
            var renamed = status is "R" or "C";
            var oldPath = renamed && index + 1 < tokens.Length ? tokens[index + 1] : null;
            var pathIndex = renamed ? index + 2 : index + 1;
            if (pathIndex >= tokens.Length)
            {
                yield break;
            }

            var blob = status == Deleted ? $"{Deleted}:{fields[2]}" : fields[3];
            yield return new RawEntry(tokens[pathIndex], oldPath, status, blob);
            index = pathIndex;
        }
    }

    private static Dictionary<string, (int Added, int Removed, bool Binary)> Counts(string numstat)
    {
        var counts = new Dictionary<string, (int, int, bool)>(StringComparer.Ordinal);
        var tokens = numstat.Split(Separator);
        for (var index = 0; index < tokens.Length; index++)
        {
            var fields = tokens[index].Split('\t');
            if (fields.Length < 3)
            {
                continue;
            }

            var binary = fields[0] == Binary;
            var path = fields[2];
            if (path.Length == 0 && index + 2 < tokens.Length)
            {
                path = tokens[index + 2];
                index += 2;
            }

            counts[path] = (binary ? 0 : int.Parse(fields[0]), binary ? 0 : int.Parse(fields[1]), binary);
        }

        return counts;
    }

    [GeneratedRegex("^[0-9a-f]{40}([0-9a-f]{24})?$")]
    private static partial Regex ObjectId();
}
