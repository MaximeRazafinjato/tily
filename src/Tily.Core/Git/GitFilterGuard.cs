namespace Tily.Core.Git;

public static class GitFilterGuard
{
    private const string FilterSection = "filter.";
    private const char KeySeparator = '.';
    private const char ValueSeparator = '=';

    public static GitRunOptionsModel Reading(GitRepository repository, bool literalPaths = false) =>
        GitRunOptionsModel.Reading with { LiteralPaths = literalPaths, Settings = NeutralizedFilters(repository) };

    public static IReadOnlyList<string> NeutralizedFilters(GitRepository repository)
    {
        var names = repository.RepositorySettingNames() ?? throw new GitCommandException("Configuration Git du dépôt illisible : lecture des fichiers suspendue.", string.Empty);
        var drivers = names
            .Where(name => name.StartsWith(FilterSection, StringComparison.OrdinalIgnoreCase) && name.LastIndexOf(KeySeparator) > FilterSection.Length)
            .Select(name => name[FilterSection.Length..name.LastIndexOf(KeySeparator)])
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (drivers.FirstOrDefault(driver => driver.Contains(ValueSeparator)) is { } invalid)
        {
            throw new GitCommandException($"Le dépôt déclare un filtre Git au nom invalide : « {invalid} ». Lecture des fichiers suspendue.", string.Empty);
        }

        return drivers.SelectMany(driver => new[] { $"filter.{driver}.clean=", $"filter.{driver}.process=", $"filter.{driver}.required=false" }).ToList();
    }
}
