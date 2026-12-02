using System.Globalization;
using System.Text.RegularExpressions;

namespace Tily.Core.Git;

public sealed record LineCommitModel(string Sha, string Short, string Author, string Email, DateTimeOffset Date, string Subject, string? Reference, IReadOnlyList<string> Branches);

public sealed record LineHistoryModel(string Root, string Relative, int Line, string Text, bool Uncommitted, IReadOnlyList<LineCommitModel> Commits, bool Truncated);

public sealed partial class GitLineHistory
{
    public const int MaxCommits = 20;
    public const int MaxBranches = 30;
    public const int MaxTextChars = 300;
    public const int MaxRevisionChars = 200;

    private const char RecordSeparator = '\u001e';
    private const char FieldSeparator = '\u001f';
    private const string Format = "--format=%x1e%H%x1f%h%x1f%an%x1f%ae%x1f%aI%x1f%s";
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(1);

    private readonly GitRunner _runner;

    public GitLineHistory(GitRunner runner) => _runner = runner;

    public LineHistoryModel Of(string path, int line, string? revision = null)
    {
        if (string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path) || (revision is null && !File.Exists(path)))
        {
            throw new GitCommandException($"Fichier introuvable : {path}", string.Empty);
        }

        if (revision is not null && (revision.Length is 0 or > MaxRevisionChars || revision.StartsWith('-') || revision.Any(char.IsWhiteSpace)))
        {
            throw new GitCommandException("Révision invalide.", string.Empty);
        }

        if (line < 1)
        {
            throw new GitCommandException("Numéro de ligne invalide.", string.Empty);
        }

        var repository = GitRepository.Open(_runner, ExistingFolderOf(path));
        var relative = Path.GetRelativePath(repository.Root, path).Replace('\\', '/');
        var options = new GitRunOptionsModel(Timeout: Timeout);
        var blame = revision is null
            ? repository.Run(options, "blame", "--porcelain", "-L", $"{line},{line}", "--", relative)
            : repository.Run(options, "blame", "--porcelain", "-L", $"{line},{line}", revision, "--", relative);
        if (!blame.Succeeded)
        {
            throw new GitCommandException(BlameFailure(blame.Details, relative, line, revision), blame.Details);
        }

        var origin = ParseBlame(blame.Output);
        if (origin.Sha.All(character => character == '0'))
        {
            return new LineHistoryModel(repository.Root, relative, line, origin.Text, true, [], false);
        }

        var log = repository.Run(options, "log", "-L", $"{origin.Line},{origin.Line}:{origin.Path}", "-s", $"-n{MaxCommits + 1}", Format, origin.Sha);
        var commits = ParseLog(GitRepository.Require(log, "Impossible de lire l’historique de la ligne."));
        var kept = commits.Take(MaxCommits).Select(commit => commit with { Branches = BranchesContaining(repository, commit.Sha) }).ToList();
        return new LineHistoryModel(repository.Root, relative, line, origin.Text, false, kept, commits.Count > MaxCommits);
    }

    public static (string Sha, int Line, string Path, string Text) ParseBlame(string output)
    {
        var lines = output.Split('\n');
        var header = lines[0].Split(' ');
        if (header.Length < 3 || !int.TryParse(header[1], out var originalLine))
        {
            throw new GitCommandException("Réponse de git blame inattendue.", output);
        }

        var path = lines.FirstOrDefault(entry => entry.StartsWith("filename ", StringComparison.Ordinal))?["filename ".Length..].TrimEnd('\r') ?? string.Empty;
        var text = lines.FirstOrDefault(entry => entry.StartsWith('\t'))?[1..].TrimEnd('\r') ?? string.Empty;
        return (header[0], originalLine, path, Clip(text));
    }

    public static List<LineCommitModel> ParseLog(string output) =>
        output.Split(RecordSeparator, StringSplitOptions.RemoveEmptyEntries)
            .Select(record => record.Trim('\n', '\r').Split(FieldSeparator))
            .Where(fields => fields.Length >= 6)
            .Select(fields => new LineCommitModel(fields[0], fields[1], fields[2], fields[3], DateTimeOffset.Parse(fields[4], CultureInfo.InvariantCulture), fields[5], ReferenceOf(fields[5]), []))
            .ToList();

    public static string? ReferenceOf(string subject)
    {
        var matches = ReferencePattern().Matches(subject);
        return matches.Count > 0 ? matches[^1].Value.Trim('(', ')', ' ') : null;
    }

    private static List<string> BranchesContaining(GitRepository repository, string sha) =>
        repository.Run("for-each-ref", "--contains", sha, $"--count={MaxBranches}", "--format=%(refname:short)", "refs/heads")
            .Output.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToList();

    private static string ExistingFolderOf(string path)
    {
        var folder = Path.GetDirectoryName(path);
        while (folder is not null && !Directory.Exists(folder))
        {
            folder = Path.GetDirectoryName(folder);
        }

        return folder ?? throw new GitCommandException($"Fichier introuvable : {path}", string.Empty);
    }

    private static string BlameFailure(string details, string relative, int line, string? revision) => details switch
    {
        _ when revision is not null && details.Contains("no such path", StringComparison.OrdinalIgnoreCase) => $"{relative} n’existe pas dans {GitRepository.Short(revision)}.",
        _ when details.Contains("no such path", StringComparison.OrdinalIgnoreCase) => $"{relative} n’est pas suivi par Git : la ligne n’a pas d’historique.",
        _ when details.Contains("has only", StringComparison.OrdinalIgnoreCase) => $"La ligne {line} n’existe pas dans {relative}.",
        _ => $"Impossible de lire l’origine de la ligne {line} de {relative}."
    };

    private static string Clip(string text) => text.Length > MaxTextChars ? text[..MaxTextChars] + "…" : text;

    [GeneratedRegex(@"(?:^|[\s(])[#!]\d+\)?")]
    private static partial Regex ReferencePattern();
}
