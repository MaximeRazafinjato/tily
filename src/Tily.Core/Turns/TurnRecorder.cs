using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Tily.Core.Git;
using Tily.Core.Review;
using Tily.Core.Session;

namespace Tily.Core.Turns;

public sealed class TurnRecorder
{
    private const int MaxTurns = 50;
    private const int MaxSummaryChars = 2000;
    private const int MaxListedFiles = 5;
    private const string RefPrefix = "refs/tily/tours/";
    private const string BeforeRef = "avant";
    private const string AfterRef = "apres";
    private const string RedoRef = "retablir";
    private const string TurnRunning = "Un tour de Claude est en cours dans ce dépôt : attendez qu’il finisse.";
    private const string SnapshotsGone = "Les instantanés de ce tour ne sont plus dans le dépôt : il ne peut plus être annulé ni rétabli.";

    private readonly GitRunner _runner;
    private readonly string _directory;
    private readonly object _sync = new();

    public TurnRecorder(GitRunner runner, string dataDirectory)
    {
        _runner = runner;
        _directory = Path.Combine(dataDirectory, "turns");
    }

    public AgentTurnModel Begin(string folder, string pane, DateTime nowUtc)
    {
        var repository = GitRepository.Open(_runner, folder);
        var before = WorkingTreeSnapshot.Take(_runner, repository);
        lock (_sync)
        {
            var turns = Current(repository);
            var replaced = turns.Where(turn => turn.Pane == pane && turn.EndedAtUtc is null).ToList();
            turns.RemoveAll(replaced.Contains);
            var turn = new AgentTurnModel { Id = Guid.NewGuid().ToString("N"), Pane = pane, Number = (turns.LastOrDefault()?.Number ?? 0) + 1, StartedAtUtc = nowUtc, Before = before, Origin = OriginOf(repository.Root) };
            Keep(repository, turn.Id, BeforeRef, before);
            turns.Add(turn);
            var kept = turns.TakeLast(MaxTurns).ToList();
            Drop(repository, [.. replaced, .. turns.Except(kept)]);
            Save(repository.Root, kept);
            return turn;
        }
    }

    public AgentTurnModel? End(string folder, string pane, string? summary, DateTime nowUtc)
    {
        var repository = GitRepository.Open(_runner, folder);
        var after = WorkingTreeSnapshot.Take(_runner, repository);
        lock (_sync)
        {
            var turns = Current(repository);
            var turn = turns.LastOrDefault(candidate => candidate.Pane == pane && candidate.EndedAtUtc is null);
            if (turn is null)
            {
                return null;
            }

            turn.EndedAtUtc = nowUtc;
            turn.After = after;
            turn.Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim()[..Math.Min(summary.Trim().Length, MaxSummaryChars)];
            turn.Files = FilesBetween(repository, turn.Before, after);
            Keep(repository, turn.Id, AfterRef, after);
            Save(repository.Root, turns);
            return turn;
        }
    }

    public IReadOnlyList<AgentTurnModel> List(string folder)
    {
        var repository = GitRepository.Open(_runner, folder);
        lock (_sync)
        {
            return Current(repository);
        }
    }

    public AgentTurnModel Undo(string folder, string id)
    {
        var repository = GitRepository.Open(_runner, folder);
        lock (_sync)
        {
            var turns = Current(repository);
            var turn = Ended(turns, id);
            if (turn.Undone)
            {
                throw new TurnException("Ce tour est déjà annulé.");
            }

            RequireQuiet(turns);
            RequireSnapshots(repository, turn.Before, turn.After!);
            var now = WorkingTreeSnapshot.Take(_runner, repository);
            RequireUnchanged(repository, turn.After!, now, turn, "depuis la fin de ce tour : l’annuler effacerait ces changements");
            RestoreAll(repository, turn.Before, now, turn);
            turn.Redo = now;
            turn.Undone = true;
            Keep(repository, turn.Id, RedoRef, now);
            Save(repository.Root, turns);
            return turn;
        }
    }

    public AgentTurnModel Redo(string folder, string id)
    {
        var repository = GitRepository.Open(_runner, folder);
        lock (_sync)
        {
            var turns = Current(repository);
            var turn = Ended(turns, id);
            if (!turn.Undone || turn.Redo is null)
            {
                throw new TurnException("Ce tour n’est pas annulé.");
            }

            RequireQuiet(turns);
            RequireSnapshots(repository, turn.Before, turn.Redo);
            var now = WorkingTreeSnapshot.Take(_runner, repository);
            RequireUnchanged(repository, turn.Before, now, turn, "depuis l’annulation : rétablir le tour effacerait ces changements");
            RestoreAll(repository, turn.Redo, now, turn);
            turn.Undone = false;
            Save(repository.Root, turns);
            return turn;
        }
    }

    private List<AgentTurnModel> Current(GitRepository repository)
    {
        var turns = Load(repository.Root);
        var origin = OriginOf(repository.Root);
        var stale = turns.Where(turn => turn.Origin is not null && turn.Origin != origin).ToList();
        if (stale.Count > 0)
        {
            Drop(repository, stale);
            turns.RemoveAll(stale.Contains);
            Save(repository.Root, turns);
        }

        return turns;
    }

    private static string OriginOf(string root)
    {
        var git = Path.Combine(root, ".git");
        var created = File.Exists(git) ? File.GetCreationTimeUtc(git) : Directory.Exists(git) ? Directory.GetCreationTimeUtc(git) : DateTime.MinValue;
        return created.Ticks.ToString(CultureInfo.InvariantCulture);
    }

    private static AgentTurnModel Ended(List<AgentTurnModel> turns, string id) =>
        turns.FirstOrDefault(turn => turn.Id == id && turn.EndedAtUtc is not null) ?? throw new TurnException("Tour introuvable ou encore en cours.");

    private static void RequireQuiet(List<AgentTurnModel> turns)
    {
        if (turns.Any(turn => turn.EndedAtUtc is null))
        {
            throw new TurnException(TurnRunning);
        }
    }

    private static void RequireSnapshots(GitRepository repository, params string[] trees)
    {
        if (trees.Any(tree => !repository.Run("cat-file", "-e", $"{tree}^{{tree}}").Succeeded))
        {
            throw new TurnException(SnapshotsGone);
        }
    }

    private static void RequireUnchanged(GitRepository repository, string expected, string now, AgentTurnModel turn, string reason)
    {
        var changed = repository.Read(["--literal-pathspecs", "diff", "--no-renames", "--name-only", expected, now, "--", .. turn.Files.Select(file => file.Path)])
            .Split('\n', StringSplitOptions.RemoveEmptyEntries);
        if (changed.Length > 0)
        {
            var listed = string.Join(", ", changed.Take(MaxListedFiles)) + (changed.Length > MaxListedFiles ? "…" : string.Empty);
            throw new TurnException($"{(changed.Length == 1 ? "Un fichier du tour a changé" : $"{changed.Length} fichiers du tour ont changé")} ({listed}) {reason}.");
        }
    }

    private static void RestoreAll(GitRepository repository, string tree, string rollback, AgentTurnModel turn)
    {
        var paths = turn.Files.Select(file => file.Path).ToList();
        try
        {
            paths.ForEach(path => Restore(repository, tree, path));
        }
        catch (Exception exception) when (exception is GitCommandException or IOException or UnauthorizedAccessException)
        {
            foreach (var path in paths)
            {
                try
                {
                    Restore(repository, rollback, path);
                }
                catch (Exception ignored) when (ignored is GitCommandException or IOException or UnauthorizedAccessException)
                {
                }
            }

            throw new TurnException($"Opération interrompue, fichiers remis comme avant : {exception.Message}");
        }
    }

    private static void Restore(GitRepository repository, string tree, string path)
    {
        if (repository.Run("cat-file", "-e", $"{tree}:{path}").Succeeded)
        {
            GitRepository.Require(repository.Run("--literal-pathspecs", "restore", $"--source={tree}", "--worktree", "--", path), $"Impossible de remettre {path} dans son état.");
            return;
        }

        var file = Path.Combine(repository.Root, path.Replace('/', Path.DirectorySeparatorChar));
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    private static void Keep(GitRepository repository, string id, string name, string tree) =>
        repository.Run("update-ref", $"{RefPrefix}{id}/{name}", tree);

    private static void Drop(GitRepository repository, IEnumerable<AgentTurnModel> turns)
    {
        foreach (var turn in turns)
        {
            foreach (var name in new[] { BeforeRef, AfterRef, RedoRef })
            {
                repository.Run("update-ref", "-d", $"{RefPrefix}{turn.Id}/{name}");
            }
        }
    }

    private static List<TurnFileModel> FilesBetween(GitRepository repository, string before, string after)
    {
        var statuses = repository.Read("diff", "--no-renames", "--name-status", before, after)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t'))
            .Where(parts => parts.Length == 2)
            .ToDictionary(parts => parts[1], parts => parts[0]);
        return repository.Read("diff", "--no-renames", "--numstat", before, after)
            .Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Select(line => line.Split('\t'))
            .Where(parts => parts.Length == 3)
            .Select(parts => new TurnFileModel(parts[2], statuses.GetValueOrDefault(parts[2], "M"), Count(parts[0]), Count(parts[1])))
            .ToList();
    }

    private static int Count(string value) => int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var count) ? count : 0;

    private string FileFor(string root)
    {
        var hash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(Path.GetFullPath(root).ToLowerInvariant())))[..24];
        return Path.Combine(_directory, $"{hash}.json");
    }

    private List<AgentTurnModel> Load(string root)
    {
        var file = FileFor(root);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<List<AgentTurnModel>>(File.ReadAllText(file), SessionRepository.JsonOptions) ?? [] : [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    private void Save(string root, List<AgentTurnModel> turns)
    {
        Directory.CreateDirectory(_directory);
        AtomicFile.Write(FileFor(root), JsonSerializer.Serialize(turns, SessionRepository.JsonOptions));
    }
}
