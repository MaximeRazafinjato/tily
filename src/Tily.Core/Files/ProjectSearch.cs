using Tily.Core.Git;
using Tily.Core.Worktrees;

namespace Tily.Core.Files;

public sealed record ProjectSearchQueryModel(string Pattern, bool MatchCase, bool WholeWord, bool Regex, bool AllWorktrees = false);

public sealed record SearchMatchModel(int Line, int Column, string Text);

public sealed record SearchFileModel(string Path, string Relative, IReadOnlyList<SearchMatchModel> Matches, string? Worktree = null);

public sealed record ProjectSearchModel(string Root, IReadOnlyList<SearchFileModel> Files, int Total, bool Truncated);

public sealed class ProjectSearchException(string message) : Exception(message);

public sealed class ProjectSearch
{
    public const int MaxPatternChars = 500;
    public const int MaxMatches = 2000;
    public const int MaxMatchesPerFile = 200;
    public const int MaxLineChars = 300;
    public const int MaxWorktrees = 20;

    private const int NoMatch = 1;
    private static readonly TimeSpan Timeout = TimeSpan.FromMinutes(2);

    private readonly GitRunner _runner;

    public ProjectSearch(GitRunner runner) => _runner = runner;

    public ProjectSearchModel Search(string folder, ProjectSearchQueryModel query)
    {
        if (string.IsNullOrWhiteSpace(query.Pattern) || query.Pattern.Length > MaxPatternChars)
        {
            throw new ProjectSearchException($"Saisissez un texte à chercher ({MaxPatternChars} caractères au plus).");
        }

        var location = GitRepository.Locate(_runner, folder) ?? throw new ProjectSearchException("Ce dossier n’est pas dans un dépôt Git : la recherche parcourt les fichiers suivis et non ignorés d’un dépôt.");
        var roots = query.AllWorktrees ? WorktreesOf(location) : [(location.Root, (string?)null)];
        var files = new List<SearchFileModel>();
        var total = 0;
        var truncated = false;
        for (var index = 0; index < roots.Count && !truncated; index++)
        {
            var (root, worktree) = roots[index];
            var output = _runner.Run(root, Arguments(query), new GitRunOptionsModel(Timeout: Timeout));
            if (!output.Succeeded && output.ExitCode != NoMatch)
            {
                throw new ProjectSearchException(query.Regex ? $"Expression régulière refusée par git grep : {Clip(output.Details)}" : $"La recherche a échoué : {Clip(output.Details)}");
            }

            var part = Parse(root, output.ExitCode == NoMatch ? string.Empty : output.Output, MaxMatches - total, worktree);
            files.AddRange(part.Files);
            total += part.Total;
            truncated = part.Truncated || (total >= MaxMatches && index < roots.Count - 1);
        }

        return new ProjectSearchModel(location.Root, files, total, truncated);
    }

    private List<(string Root, string? Worktree)> WorktreesOf(GitLocationModel location)
    {
        var current = WorktreeLister.NormalizePath(location.Root);
        return WorktreeLister.TryList(new GitRepository(_runner, location))
            .Where(worktree => !worktree.Prunable && Directory.Exists(worktree.Path))
            .OrderBy(worktree => string.Equals(worktree.Path, current, StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .Take(MaxWorktrees)
            .Select(worktree => (worktree.Path, (string?)(worktree.Branch ?? Path.GetFileName(worktree.Path))))
            .DefaultIfEmpty((location.Root, null))
            .ToList();
    }

    public static ProjectSearchModel Parse(string root, string output, int limit = MaxMatches, string? worktree = null)
    {
        var files = new List<SearchFileModel>();
        var total = 0;
        var truncated = false;
        foreach (var line in output.Split('\n', StringSplitOptions.RemoveEmptyEntries))
        {
            var parts = line.TrimEnd('\r').Split('\0', 4);
            if (parts.Length < 4 || !int.TryParse(parts[1], out var number) || !int.TryParse(parts[2], out var column))
            {
                continue;
            }

            if (total >= limit)
            {
                truncated = true;
                break;
            }

            var relative = parts[0];
            if (files.Count == 0 || files[^1].Relative != relative)
            {
                files.Add(new SearchFileModel(Path.GetFullPath(Path.Combine(root, relative.Replace('/', Path.DirectorySeparatorChar))), relative, new List<SearchMatchModel>(), worktree));
            }

            ((List<SearchMatchModel>)files[^1].Matches).Add(new SearchMatchModel(number, column, Clip(parts[3])));
            total++;
        }

        return new ProjectSearchModel(root, files, total, truncated);
    }

    private static List<string> Arguments(ProjectSearchQueryModel query)
    {
        var arguments = new List<string> { "grep", "-z", "-n", "--column", "-I", "--no-color", "--untracked", $"--max-count={MaxMatchesPerFile}" };
        if (!query.MatchCase)
        {
            arguments.Add("-i");
        }

        if (query.WholeWord)
        {
            arguments.Add("-w");
        }

        arguments.Add(query.Regex ? "-P" : "-F");
        arguments.Add("-e");
        arguments.Add(query.Pattern);
        return arguments;
    }

    private static string Clip(string text)
    {
        var trimmed = text.Trim();
        return trimmed.Length > MaxLineChars ? trimmed[..MaxLineChars] + "…" : trimmed;
    }
}
