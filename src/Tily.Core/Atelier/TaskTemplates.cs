namespace Tily.Core.Atelier;

public sealed record TaskTemplateModel(string Id, string Title, string Brief, bool PlanFirst, string Source);

public static class TaskTemplates
{
    public const string ProjectFolder = ".tily/modeles";
    public const string ProjectSource = "Projet";
    public const string TilySource = "Tily";

    private const int MaxFiles = 30;
    private const int MaxChars = 20_000;
    private const string PlanFirstMarker = "<!-- plan d’abord -->";

    public static IReadOnlyList<TaskTemplateModel> BuiltIn { get; } =
    [
        new("tily:dependances", "Mise à jour des dépendances",
            "Mets à jour les dépendances du projet (versions mineures et correctifs ; les versions majeures seulement si elles passent sans changement de code). Vérifie que le build, le lint et les tests passent, puis résume les mises à jour notables et ce qu’il reste à faire pour les versions majeures.",
            false, TilySource),
        new("tily:erreur", "Corriger une erreur",
            "Erreur à corriger :\n\n(collez ici le message, la pile ou le lien de l’erreur)\n\nReproduis-la, trouve sa cause, corrige-la avec un test qui la couvre, puis explique en quelques lignes la cause et le correctif.",
            false, TilySource),
        new("tily:securite", "Revue de sécurité",
            "Relis le code de ce dépôt du point de vue de la sécurité : entrées non validées, injections, secrets dans le code, droits et authentification, dépendances vulnérables. Classe les problèmes par gravité, avec fichier et ligne, et propose un correctif pour chacun. Ne modifie rien sans me le proposer d’abord.",
            true, TilySource)
    ];

    public static IReadOnlyList<TaskTemplateModel> For(string? repository) =>
        [.. ProjectTemplates(repository), .. BuiltIn];

    public static TaskTemplateModel? Parse(string name, string text)
    {
        var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
        var planFirst = lines.RemoveAll(line => line.Trim() == PlanFirstMarker) > 0;
        var heading = lines.FindIndex(line => line.TrimStart().StartsWith("# ", StringComparison.Ordinal));
        var title = heading >= 0 ? lines[heading].TrimStart()[2..].Trim() : Humanize(name);
        if (heading >= 0)
        {
            lines.RemoveAt(heading);
        }

        var brief = string.Join("\n", lines).Trim();
        return title.Length == 0 || brief.Length == 0 ? null : new TaskTemplateModel($"projet:{name}", title, brief, planFirst, ProjectSource);
    }

    private static IEnumerable<TaskTemplateModel> ProjectTemplates(string? repository)
    {
        var folder = string.IsNullOrWhiteSpace(repository) ? null : Path.Combine(repository, ".tily", "modeles");
        if (folder is null || !Directory.Exists(folder))
        {
            return [];
        }

        return Directory.EnumerateFiles(folder, "*.md")
            .Order(StringComparer.OrdinalIgnoreCase)
            .Take(MaxFiles)
            .Where(file => new FileInfo(file).Length <= MaxChars * 4)
            .Select(file => Parse(Path.GetFileNameWithoutExtension(file), File.ReadAllText(file)))
            .OfType<TaskTemplateModel>()
            .Where(template => template.Brief.Length <= MaxChars)
            .ToList();
    }

    private static string Humanize(string name)
    {
        var words = name.Replace('-', ' ').Replace('_', ' ').Trim();
        return words.Length == 0 ? words : char.ToUpperInvariant(words[0]) + words[1..];
    }
}
