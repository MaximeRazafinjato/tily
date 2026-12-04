using System.Globalization;
using System.Text;
using Tily.Core.Mcp;
using Tily.Core.Session;

namespace Tily.Core.Atelier;

public static class MissionFolders
{
    public const string Results = "résultats";
    public const string Agents = "agents";
    public const string Brief = "MISSION.md";
    public const string AgentBrief = "AGENT.md";
    public const string Journal = "journal.md";
    public const int MaxTitleLength = 120;
    public const int MaxTextLength = 20000;

    private const int SlugLength = 48;
    private const string DefaultSlug = "mission";

    private static readonly IReadOnlyDictionary<MissionKind, string> KindLabels = new Dictionary<MissionKind, string>
    {
        [MissionKind.Research] = "recherche et collecte",
        [MissionKind.Tool] = "construction d’un outil"
    };

    private static readonly IReadOnlyDictionary<MissionKind, string> Deliverables = new Dictionary<MissionKind, string>
    {
        [MissionKind.Research] = "un rapport lisible (rapport.md dans " + "{0}" + ") qui cite ses sources par leurs liens, et les données collectées dans un format réutilisable (CSV ou JSON), dédoublonnées et datées",
        [MissionKind.Tool] = "un outil qui marche, dans un dossier à son nom sous " + "{0}" + ", avec un README.md qui dit à quoi il sert, comment l’installer et comment le lancer ; vérifie qu’il se lance et fait ce qui est demandé avant de terminer, tests compris s’il y a lieu"
    };

    private static readonly IReadOnlyDictionary<MissionAutonomy, string> AutonomyLabels = new Dictionary<MissionAutonomy, string>
    {
        [MissionAutonomy.All] = "tout, commandes comprises",
        [MissionAutonomy.Edits] = "modifications sans demander, commandes sur demande",
        [MissionAutonomy.Ask] = "tout sur demande"
    };

    private static readonly IReadOnlyDictionary<MissionAutonomy, string> PermissionModes = new Dictionary<MissionAutonomy, string>
    {
        [MissionAutonomy.All] = "bypassPermissions",
        [MissionAutonomy.Edits] = "acceptEdits",
        [MissionAutonomy.Ask] = "default"
    };

    public static MissionFolderModel Create(string atelierRoot, string? title, string? objective, MissionKind kind, MissionAutonomy autonomy, DateTime now)
    {
        var name = Require(title, MaxTitleLength, "Donnez un titre à la mission.", "Titre de mission trop long : 120 caractères au plus.");
        var goal = Require(objective, MaxTextLength, "Décrivez l’objectif de la mission.", "Objectif trop long : 20 000 caractères au plus.");
        Directory.CreateDirectory(atelierRoot);
        var folder = Unique(atelierRoot, Slug(name));
        Directory.CreateDirectory(Path.Combine(folder, Agents));
        Directory.CreateDirectory(Path.Combine(folder, Results));
        AtomicFile.Write(Path.Combine(folder, Brief), $"# {name}\n\n{goal}\n\n- Type : {KindLabels[kind]}\n- Autonomie : {AutonomyLabels[autonomy]}\n- Créée le {now.ToString("dd/MM/yyyy HH:mm", CultureInfo.InvariantCulture)}\n");
        AppendJournal(folder, now, $"Mission créée : {name}");
        return new MissionFolderModel(folder, Path.GetFileName(folder), CommandFor(autonomy), ChiefPrompt(name, goal, folder, kind));
    }

    public static string ChiefPrompt(string title, string objective, string folder, MissionKind kind) =>
        $"""
        Tu es le chef d’orchestre de la mission « {title} », lancée depuis l’Atelier de Tily.

        Objectif :
        {objective}

        Dossier de la mission : {folder}
        - {Brief} décrit la mission ; {Journal} est tenu par Tily.
        - Dépose ce que la mission rend dans {Path.Combine(folder, Results)}.
        - Livrable attendu : {string.Format(CultureInfo.InvariantCulture, Deliverables[kind], Results)}.

        Comment travailler :
        1. Écris ton plan dans plan.md, en étapes à cocher au fil de l’eau.
        2. Découpe le travail en parties indépendantes et confie chacune à un agent avec l’outil tily_agent_start (un nom court et une consigne complète). Chaque agent est une session de Claude Code à part, ouverte dans le dossier de la mission, et son dossier à lui dans {Agents}.
        3. Suis-les avec tily_agent_wait (qui rend la main dès qu’un agent a fini ou pose une question) et tily_agents ; réponds-leur ou relance-les avec tily_agent_message, arrête un agent devenu inutile avec tily_agent_stop.
        4. Assemble leurs résultats dans {Results}, puis termine par tily_mission_done avec un résumé.
        Si ces outils ne sont pas disponibles, fais le travail toi-même.
        """;

    public static string AgentPrompt(string agentName, string missionTitle, string brief, string agentFolder, string missionFolder) =>
        $"""
        Tu es l’agent « {agentName} » de la mission « {missionTitle} », lancé par son chef d’orchestre dans l’Atelier de Tily.

        Ta consigne :
        {brief}

        Ta session de Claude Code est ouverte dans le dossier de la mission, {missionFolder}, que tu partages avec les autres agents. Ton dossier à toi est {agentFolder} (ta consigne est dans {AgentBrief}) : travaille dedans, et dépose tes livrables dans ton dossier ou dans {Path.Combine(missionFolder, Results)}.
        Quand tu as fini, termine par un court résumé de ce que tu as produit et où : c’est ce que lira ton chef.
        """;

    public static MissionAgentFolderModel CreateAgent(string missionFolder, string? missionTitle, string? name, string? brief, MissionAutonomy autonomy, DateTime now)
    {
        if (!File.Exists(Path.Combine(missionFolder, Brief)))
        {
            throw new MissionException($"Dossier de mission introuvable : {missionFolder}");
        }

        var agentName = Require(name, MaxTitleLength, "Donnez un nom à l’agent.", "Nom d’agent trop long : 120 caractères au plus.");
        var text = Require(brief, MaxTextLength, "Donnez une consigne à l’agent.", "Consigne trop longue : 20 000 caractères au plus.");
        var folder = Unique(Path.Combine(missionFolder, Agents), Slug(agentName));
        Directory.CreateDirectory(folder);
        AtomicFile.Write(Path.Combine(folder, AgentBrief), $"# {agentName}\n\n{text}\n");
        AppendJournal(missionFolder, now, $"Agent lancé : {agentName}");
        var title = string.IsNullOrWhiteSpace(missionTitle) ? Path.GetFileName(missionFolder) : missionTitle.Trim();
        return new MissionAgentFolderModel(folder, agentName, CommandFor(autonomy), AgentPrompt(agentName, title, text, folder, missionFolder));
    }

    public static void AppendJournal(string missionFolder, DateTime now, string line)
    {
        if (File.Exists(Path.Combine(missionFolder, Brief)))
        {
            File.AppendAllText(Path.Combine(missionFolder, Journal), $"- {now.ToString("dd/MM HH:mm", CultureInfo.InvariantCulture)} {line.ReplaceLineEndings(" ").Trim()}\n", new UTF8Encoding(false));
        }
    }

    public static string CommandFor(MissionAutonomy autonomy) => ClaudeCli.WithTily($"claude --permission-mode {PermissionModes[autonomy]}");

    public static string ResumeCommand(MissionAutonomy autonomy, string? sessionId) =>
        Guid.TryParseExact(sessionId, "D", out _) ? $"{CommandFor(autonomy)} --resume {sessionId}" : CommandFor(autonomy);

    public static string ResumePrompt(string title) =>
        $"La mission « {title} » a été interrompue puis reprise depuis l’Atelier de Tily. Relis plan.md et {Journal}, fais le point sur tes agents avec tily_agents "
        + "(un agent relancé sans sa conversation attend que tu lui redonnes sa consigne avec tily_agent_message), puis reprends là où tu t’étais arrêté.";

    public static string RestartPrompt(string title, string objective, string folder, MissionKind kind) =>
        ChiefPrompt(title, objective, folder, kind)
        + $"\n\nLa mission a déjà commencé avant une interruption, mais ta conversation n’a pas pu être reprise : relis plan.md et {Journal}, fais le point sur les agents avec tily_agents (un agent relancé sans sa conversation attend que tu lui redonnes sa consigne avec tily_agent_message), et ne refais pas ce qui est déjà fait.";

    public static string RunPrompt(string title, string objective, string folder, MissionKind kind, DateTime when) =>
        ChiefPrompt(title, objective, folder, kind)
        + $"\n\nC’est une nouvelle exécution de la mission, le {MissionSchedule.Describe(when)}. Les exécutions précédentes ont laissé leurs livrables dans {Results}, leurs agents dans {Agents} et leur trace dans {Journal} : pars de là, mets à jour ce qui a changé plutôt que de tout refaire, et dis ce qui est nouveau dans le résumé de tily_mission_done.";

    public static string Slug(string text)
    {
        var builder = new StringBuilder();
        foreach (var character in text.Normalize(NormalizationForm.FormD).ToLowerInvariant())
        {
            if (CharUnicodeInfo.GetUnicodeCategory(character) == UnicodeCategory.NonSpacingMark)
            {
                continue;
            }

            builder.Append(char.IsAsciiLetterOrDigit(character) ? character : '-');
        }

        var slug = string.Join('-', builder.ToString().Split('-', StringSplitOptions.RemoveEmptyEntries));
        slug = slug.Length > SlugLength ? slug[..SlugLength].TrimEnd('-') : slug;
        return slug.Length == 0 ? DefaultSlug : slug;
    }

    private static string Require(string? value, int maxLength, string empty, string tooLong)
    {
        var text = value?.Trim() ?? string.Empty;
        return text.Length == 0 ? throw new MissionException(empty) : text.Length > maxLength ? throw new MissionException(tooLong) : text;
    }

    private static string Unique(string parent, string slug)
    {
        var candidate = Path.Combine(parent, slug);
        for (var index = 2; Directory.Exists(candidate) || File.Exists(candidate); index++)
        {
            candidate = Path.Combine(parent, $"{slug}-{index.ToString(CultureInfo.InvariantCulture)}");
        }

        return candidate;
    }
}
