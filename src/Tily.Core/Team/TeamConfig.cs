using System.Text.Json;
using Tily.Core.Session;

namespace Tily.Core.Team;

public sealed record TeamTasksModel
{
    public string? Branch { get; init; }

    public string? Base { get; init; }

    public bool? PlanFirst { get; init; }

    public IReadOnlyList<string> Reviewers { get; init; } = [];
}

public sealed record TeamWorktreesModel
{
    public string? Install { get; init; }

    public bool? ReplicateDatabase { get; init; }

    public IReadOnlyList<string> AfterCreate { get; init; } = [];
}

public sealed record TeamStartupTabModel
{
    public string Name { get; init; } = string.Empty;

    public string? Command { get; init; }

    public string? Url { get; init; }
}

public sealed record TeamStartupModel
{
    public IReadOnlyList<TeamStartupTabModel> Tabs { get; init; } = [];
}

public sealed record TeamConfigModel
{
    public TeamTasksModel Tasks { get; init; } = new();

    public TeamWorktreesModel Worktrees { get; init; } = new();

    public TeamStartupModel Startup { get; init; } = new();
}

public sealed record TeamConfigReadModel(string File, bool Exists, TeamConfigModel Config, string? Error);

public static class TeamConfig
{
    public const string RelativePath = ".tily/equipe.json";
    public const int MaxPatternChars = 100;
    public const int MaxReviewers = 10;
    public const int MaxCommands = 10;
    public const int MaxCommandChars = 300;
    public const int MaxStartupTabs = 6;
    public const int MaxTabNameChars = 40;

    private static readonly JsonSerializerOptions ReadOptions = new(SessionRepository.JsonOptions) { ReadCommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true };
    private static readonly string[] Placeholders = ["{issue}", "{titre}"];

    public const int MaxReviewerInstructions = 4000;

    private static readonly JsonSerializerOptions WriteOptions = new(SessionRepository.JsonOptions) { WriteIndented = true, DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull };

    public static string FileOf(string repository) => Path.Combine(repository, ".tily", "equipe.json");

    public static string ReviewerFileOf(string repository) => Path.Combine(repository, ".tily", "relecteur.md");

    public static string ReviewerInstructions(string repository)
    {
        var file = ReviewerFileOf(repository);
        return File.Exists(file) ? File.ReadAllText(file) : string.Empty;
    }

    private static void RequireKept(TeamConfigModel requested, TeamConfigModel normalized)
    {
        if (!string.IsNullOrWhiteSpace(requested.Tasks?.Branch) && normalized.Tasks.Branch is null)
        {
            throw new InvalidOperationException($"Convention de branche invalide : « {requested.Tasks.Branch.Trim()} ». Elle doit contenir {{titre}}, sans espace ni « .. », et seulement {{issue}} comme autre marqueur.");
        }

        if (!string.IsNullOrWhiteSpace(requested.Tasks?.Base) && normalized.Tasks.Base is null)
        {
            throw new InvalidOperationException($"Base invalide : « {requested.Tasks.Base.Trim()} ».");
        }

        if (!string.IsNullOrWhiteSpace(requested.Worktrees?.Install) && normalized.Worktrees.Install is null)
        {
            throw new InvalidOperationException($"Commande d’installation invalide ({MaxCommandChars} caractères au plus, sur une ligne).");
        }

        if ((requested.Worktrees?.AfterCreate ?? []).Count(command => !string.IsNullOrWhiteSpace(command)) != normalized.Worktrees.AfterCreate.Count)
        {
            throw new InvalidOperationException($"Une commande après la création est invalide ({MaxCommands} commandes de {MaxCommandChars} caractères au plus).");
        }

        if ((requested.Startup?.Tabs ?? []).Count != normalized.Startup.Tabs.Count)
        {
            throw new InvalidOperationException($"Un onglet de démarrage est invalide : un nom de {MaxTabNameChars} caractères au plus, et soit une commande, soit une adresse http:// ou https:// ({MaxStartupTabs} onglets au plus).");
        }
    }

    public static TeamConfigReadModel Save(string repository, TeamConfigModel? config, string? reviewerInstructions)
    {
        if (!Directory.Exists(Path.Combine(repository, ".git")) && !File.Exists(Path.Combine(repository, ".git")))
        {
            throw new InvalidOperationException($"Aucun dépôt Git dans {repository} : la configuration d’équipe se range dans un dépôt.");
        }

        var instructions = reviewerInstructions?.Trim() ?? string.Empty;
        if (instructions.Length > MaxReviewerInstructions)
        {
            throw new InvalidOperationException($"Consignes du relecteur trop longues : {MaxReviewerInstructions} caractères au plus.");
        }

        var requested = config ?? new TeamConfigModel();
        var normalized = Normalized(requested);
        RequireKept(requested, normalized);
        Directory.CreateDirectory(Path.Combine(repository, ".tily"));
        AtomicFile.Write(FileOf(repository), JsonSerializer.Serialize(normalized, WriteOptions));
        var reviewerFile = ReviewerFileOf(repository);
        if (instructions.Length > 0)
        {
            AtomicFile.Write(reviewerFile, instructions + Environment.NewLine);
        }
        else if (File.Exists(reviewerFile))
        {
            File.Delete(reviewerFile);
        }

        return Read(repository);
    }

    public static TeamConfigReadModel Read(string repository)
    {
        var file = FileOf(repository);
        if (!File.Exists(file))
        {
            return new TeamConfigReadModel(file, false, new TeamConfigModel(), null);
        }

        try
        {
            var config = JsonSerializer.Deserialize<TeamConfigModel>(File.ReadAllText(file), ReadOptions) ?? new TeamConfigModel();
            return new TeamConfigReadModel(file, true, Normalized(config), null);
        }
        catch (Exception exception) when (exception is JsonException or IOException or UnauthorizedAccessException)
        {
            return new TeamConfigReadModel(file, true, new TeamConfigModel(), $"Configuration d’équipe illisible ({RelativePath}) : réglages de Tily utilisés. {exception.Message}");
        }
    }

    public static TeamConfigModel Normalized(TeamConfigModel config)
    {
        var tasks = config.Tasks ?? new TeamTasksModel();
        var worktrees = config.Worktrees ?? new TeamWorktreesModel();
        var startup = config.Startup ?? new TeamStartupModel();
        return new TeamConfigModel
        {
            Startup = new TeamStartupModel { Tabs = (startup.Tabs ?? []).Select(StartupTab).OfType<TeamStartupTabModel>().Take(MaxStartupTabs).ToList() },
            Tasks = tasks with
            {
                Branch = ValidPattern(tasks.Branch),
                Base = ValidName(tasks.Base),
                Reviewers = (tasks.Reviewers ?? []).Select(login => login?.Trim() ?? string.Empty).Where(login => login.Length is > 0 and <= 100 && !login.Any(char.IsWhiteSpace)).Distinct(StringComparer.OrdinalIgnoreCase).Take(MaxReviewers).ToList()
            },
            Worktrees = worktrees with
            {
                Install = Command(worktrees.Install),
                AfterCreate = (worktrees.AfterCreate ?? []).Select(Command).OfType<string>().Take(MaxCommands).ToList()
            }
        };
    }

    private static string? ValidPattern(string? pattern)
    {
        var text = pattern?.Trim();
        if (string.IsNullOrEmpty(text) || text.Length > MaxPatternChars || text.Any(char.IsWhiteSpace) || text.StartsWith('-') || text.Contains(".."))
        {
            return null;
        }

        var withoutPlaceholders = Placeholders.Aggregate(text, (current, placeholder) => current.Replace(placeholder, string.Empty, StringComparison.Ordinal));
        return withoutPlaceholders.Contains('{') || withoutPlaceholders.Contains('}') || !text.Contains("{titre}", StringComparison.Ordinal) ? null : text;
    }

    private static string? ValidName(string? name)
    {
        var text = name?.Trim();
        return string.IsNullOrEmpty(text) || text.Length > MaxPatternChars || text.Any(char.IsWhiteSpace) || text.StartsWith('-') || text.Contains("..") ? null : text;
    }

    private static TeamStartupTabModel? StartupTab(TeamStartupTabModel? tab)
    {
        var name = tab?.Name?.Trim() ?? string.Empty;
        var command = Command(tab?.Command);
        var url = tab?.Url?.Trim() is { } address && (address.StartsWith("http://", StringComparison.OrdinalIgnoreCase) || address.StartsWith("https://", StringComparison.OrdinalIgnoreCase)) && Uri.TryCreate(address, UriKind.Absolute, out _) ? address : null;
        return name.Length is 0 or > MaxTabNameChars || (command is null) == (url is null) ? null : new TeamStartupTabModel { Name = name, Command = command, Url = url };
    }

    private static string? Command(string? command)
    {
        var text = command?.Trim();
        return string.IsNullOrEmpty(text) || text.Length > MaxCommandChars || text.Any(char.IsControl) ? null : text;
    }
}
