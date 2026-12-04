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

    public static string FileOf(string repository) => Path.Combine(repository, ".tily", "equipe.json");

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
