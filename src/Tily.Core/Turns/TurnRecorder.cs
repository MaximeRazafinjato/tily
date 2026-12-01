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
    private const string Deleted = "D";
    private const string Added = "A";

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
            var turns = Load(repository.Root);
            turns.RemoveAll(turn => turn.Pane == pane && turn.EndedAtUtc is null);
            var turn = new AgentTurnModel { Id = Guid.NewGuid().ToString("N"), Pane = pane, Number = (turns.LastOrDefault()?.Number ?? 0) + 1, StartedAtUtc = nowUtc, Before = before };
            turns.Add(turn);
            Save(repository.Root, turns.TakeLast(MaxTurns).ToList());
            return turn;
        }
    }

    public AgentTurnModel? End(string folder, string pane, string? summary, DateTime nowUtc)
    {
        var repository = GitRepository.Open(_runner, folder);
        var after = WorkingTreeSnapshot.Take(_runner, repository);
        lock (_sync)
        {
            var turns = Load(repository.Root);
            var turn = turns.LastOrDefault(candidate => candidate.Pane == pane && candidate.EndedAtUtc is null);
            if (turn is null)
            {
                return null;
            }

            turn.EndedAtUtc = nowUtc;
            turn.After = after;
            turn.Summary = string.IsNullOrWhiteSpace(summary) ? null : summary.Trim()[..Math.Min(summary.Trim().Length, MaxSummaryChars)];
            turn.Files = FilesBetween(repository, turn.Before, after);
            Save(repository.Root, turns);
            return turn;
        }
    }

    public IReadOnlyList<AgentTurnModel> List(string folder)
    {
        var repository = GitRepository.Open(_runner, folder);
        lock (_sync)
        {
            return Load(repository.Root);
        }
    }

    public AgentTurnModel Undo(string folder, string id)
    {
        var repository = GitRepository.Open(_runner, folder);
        lock (_sync)
        {
            var turns = Load(repository.Root);
            var turn = Ended(turns, id);
            if (turn.Undone)
            {
                throw new TurnException("Ce tour est déjà annulé.");
            }

            turn.Redo = WorkingTreeSnapshot.Take(_runner, repository);
            Restore(repository, turn.Before, turn.Files.Select(file => file.Path));
            turn.Undone = true;
            Save(repository.Root, turns);
            return turn;
        }
    }

    public AgentTurnModel Redo(string folder, string id)
    {
        var repository = GitRepository.Open(_runner, folder);
        lock (_sync)
        {
            var turns = Load(repository.Root);
            var turn = Ended(turns, id);
            if (!turn.Undone || turn.Redo is null)
            {
                throw new TurnException("Ce tour n’est pas annulé.");
            }

            Restore(repository, turn.Redo, turn.Files.Select(file => file.Path));
            turn.Undone = false;
            Save(repository.Root, turns);
            return turn;
        }
    }

    private static AgentTurnModel Ended(List<AgentTurnModel> turns, string id) =>
        turns.FirstOrDefault(turn => turn.Id == id && turn.EndedAtUtc is not null) ?? throw new TurnException("Tour introuvable ou encore en cours.");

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

    private static void Restore(GitRepository repository, string tree, IEnumerable<string> paths)
    {
        foreach (var path in paths)
        {
            var present = repository.Run("cat-file", "-e", $"{tree}:{path}").Succeeded;
            if (present)
            {
                GitRepository.Require(repository.Run("restore", $"--source={tree}", "--worktree", "--", path), $"Impossible de remettre {path} dans son état.");
            }
            else
            {
                File.Delete(Path.Combine(repository.Root, path.Replace('/', Path.DirectorySeparatorChar)));
            }
        }
    }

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
