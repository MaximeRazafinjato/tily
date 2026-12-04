namespace Tily.Core.Stats;

public sealed record StatDefinitionModel(StatKind Stat, StatGroup Group, string Label, bool ReportedByInterface = false);

public static class StatCatalog
{
    public static readonly IReadOnlyList<StatDefinitionModel> All =
    [
        new(StatKind.AgentTurns, StatGroup.Agents, "Tours d’agent terminés"),
        new(StatKind.AgentSessions, StatGroup.Agents, "Sessions Claude Code"),
        new(StatKind.Subagents, StatGroup.Agents, "Sous-agents lancés"),
        new(StatKind.ToolUses, StatGroup.Agents, "Outils utilisés"),
        new(StatKind.BashUses, StatGroup.Agents, "Commandes Bash"),
        new(StatKind.ReadUses, StatGroup.Agents, "Fichiers lus"),
        new(StatKind.EditUses, StatGroup.Agents, "Fichiers modifiés"),
        new(StatKind.SearchUses, StatGroup.Agents, "Recherches"),
        new(StatKind.QuestionsAnswered, StatGroup.Agents, "Attentes répondues"),
        new(StatKind.ContextPeak, StatGroup.Agents, "Plus gros contexte (tokens)"),
        new(StatKind.ParallelAgents, StatGroup.Agents, "Agents au travail en même temps"),
        new(StatKind.ShinyEncounters, StatGroup.Companions, "Chromatiques rencontrés"),
        new(StatKind.Pets, StatGroup.Companions, "Caresses", true),
        new(StatKind.Throws, StatGroup.Companions, "Lancers", true),
        new(StatKind.Fetches, StatGroup.Companions, "Balles rapportées", true),
        new(StatKind.HighFives, StatGroup.Companions, "Tapes dans la main", true),
        new(StatKind.Stored, StatGroup.Companions, "Compagnons rangés", true),
        new(StatKind.GoreExplosions, StatGroup.Companions, "Explosions", true),
        new(StatKind.MinutesOpen, StatGroup.Usage, "Minutes d’ouverture"),
        new(StatKind.NightMinutes, StatGroup.Usage, "Minutes entre minuit et 5 h"),
        new(StatKind.DaysUsed, StatGroup.Usage, "Jours d’utilisation"),
        new(StatKind.BestStreak, StatGroup.Usage, "Meilleure série de jours"),
        new(StatKind.FirstSteps, StatGroup.Usage, "Gestes de « Bien démarrer » faits"),
        new(StatKind.WorkspacesCreated, StatGroup.Usage, "Workspaces créés"),
        new(StatKind.TabsCreated, StatGroup.Usage, "Onglets créés"),
        new(StatKind.PanesCreated, StatGroup.Usage, "Panes créés"),
        new(StatKind.PaletteCommands, StatGroup.Usage, "Commandes lancées depuis la palette", true),
        new(StatKind.WorktreesCreated, StatGroup.Usage, "Worktrees créés"),
        new(StatKind.Commits, StatGroup.Git, "Commits"),
        new(StatKind.Pushes, StatGroup.Git, "Push"),
        new(StatKind.ConflictsResolved, StatGroup.Git, "Conflits résolus"),
        new(StatKind.MergeRequests, StatGroup.Git, "MR/PR créées"),
        new(StatKind.AdventDoors, StatGroup.Noel, "Cases du calendrier de l’Avent ouvertes"),
        new(StatKind.Snowballs, StatGroup.Noel, "Boules de neige lancées", true),
        new(StatKind.ErrorFreeDays, StatGroup.Noel, "Journées de décembre sans erreur d’agent"),
        new(StatKind.SubagentsInADay, StatGroup.Noel, "Lutins lancés en une journée"),
        new(StatKind.SeasonContextPeak, StatGroup.Noel, "Plus gros contexte en saison (tokens)"),
        new(StatKind.ChristmasEveCommits, StatGroup.Noel, "Commits le 24 décembre après 20 h"),
        new(StatKind.Truces, StatGroup.Noel, "Trêves des confiseurs"),
        new(StatKind.SleighGreetings, StatGroup.Noel, "Traîneaux salués"),
        new(StatKind.HotChocolates, StatGroup.Noel, "Chocolats chauds partagés", true),
        new(StatKind.SleighGifts, StatGroup.Noel, "Cadeaux du traîneau ouverts")
    ];

    public static readonly IReadOnlySet<StatKind> Peaks = new HashSet<StatKind>([StatKind.ContextPeak, StatKind.ParallelAgents, StatKind.BestStreak, StatKind.AdventDoors, StatKind.SubagentsInADay, StatKind.SeasonContextPeak, StatKind.SleighGifts]);

    public static bool ReportedByInterface(StatKind stat) => All.Any(definition => definition.Stat == stat && definition.ReportedByInterface);

    public static bool IsSeasonal(StatKind stat) => All.Any(definition => definition.Stat == stat && definition.Group == StatGroup.Noel);
}
