using Tily.Core.Season;

namespace Tily.Core.Stats;

public sealed record CosmeticRefModel(CosmeticSlot Slot, string Id);

public sealed record AchievementDefinitionModel(string Id, string Name, string Description, AchievementTier Tier, StatKind Stat, long Goal, CosmeticRefModel? Reward, string? Event = null, bool Secret = false);

public static class AchievementCatalog
{
    private const AchievementTier Common = AchievementTier.Common;
    private const AchievementTier Rare = AchievementTier.Rare;
    private const AchievementTier Legendary = AchievementTier.Legendary;

    public static readonly IReadOnlyList<CosmeticRefModel> FreeCosmetics =
    [
        new(CosmeticSlot.Hat, "cap"),
        new(CosmeticSlot.Face, "mustache"),
        new(CosmeticSlot.Trail, "stars")
    ];

    public static readonly IReadOnlyList<AchievementDefinitionModel> All =
    [
        new("firstTurn", "Premier tour", "Mener un tour d’agent jusqu’au bout.", Common, StatKind.AgentTurns, 1, Hat("beanie")),
        new("triggerHappy", "Gâchette facile", "Faire lancer 100 commandes Bash à vos agents.", Common, StatKind.BashUses, 100, Hat("cowboy")),
        new("inTheKitchen", "Aux fourneaux", "Faire modifier 50 fichiers à vos agents.", Common, StatKind.EditUses, 50, Hat("chef")),
        new("acrobat", "Voltige", "Lancer un compagnon 10 fois.", Common, StatKind.Throws, 10, Face("clownNose")),
        new("adventurer", "Aventurier", "Utiliser Tily 3 jours.", Common, StatKind.DaysUsed, 3, Skin("rpgDrop")),
        new("tidy", "Au panier", "Ranger 5 compagnons dans la bulle.", Common, StatKind.Stored, 5, Trail("bubbles")),
        new("cuddle", "Câlin", "Caresser un compagnon 10 fois.", Common, StatKind.Pets, 10, Trail("hearts")),
        new("slowAndSteady", "Lent mais sûr", "Garder Tily ouvert 10 heures.", Common, StatKind.MinutesOpen, 600, Trail("slime")),
        new("highFive", "Tope là", "Voir deux agents se taper dans la main 3 fois.", Common, StatKind.HighFives, 3, Animation("spring")),
        new("distinguished", "Distingué", "Faire 25 commits depuis la vue Git.", Rare, StatKind.Commits, 25, Hat("topHat")),
        new("conqueror", "Conquérant", "Faire 25 push depuis la vue Git.", Rare, StatKind.Pushes, 25, Hat("viking")),
        new("delegation", "Délégation", "Voir vos agents lancer 25 sous-agents.", Rare, StatKind.Subagents, 25, Hat("propeller")),
        new("sleuth", "Fin limier", "Faire mener 200 recherches à vos agents.", Rare, StatKind.SearchUses, 200, Face("monocle")),
        new("conflictPirate", "Pirate des conflits", "Résoudre 5 conflits depuis la vue Git.", Rare, StatKind.ConflictsResolved, 5, Face("eyePatch")),
        new("rescuer", "À la rescousse", "Répondre 50 fois à un agent en attente.", Rare, StatKind.QuestionsAnswered, 50, Face("heroMask")),
        new("shortcut", "Raccourci", "Lancer 200 commandes depuis la palette.", Rare, StatKind.PaletteCommands, 200, Skin("pixel")),
        new("splash", "Ça éclabousse", "Faire exploser un compagnon 5 fois en mode gore.", Rare, StatKind.GoreExplosions, 5, Skin("slime")),
        new("nightOwl", "Noctambule", "Garder Tily ouvert une heure entre minuit et 5 h.", Rare, StatKind.NightMinutes, 60, Skin("ghost")),
        new("contributor", "Contributeur", "Créer 5 MR/PR depuis Tily.", Rare, StatKind.MergeRequests, 5, Skin("rainbow")),
        new("fetch", "Rapporte !", "Se faire rapporter la balle 25 fois.", Rare, StatKind.Fetches, 25, Skin("arcadeGhost")),
        new("builder", "Bâtisseur", "Créer 10 worktrees depuis Tily.", Rare, StatKind.WorktreesCreated, 10, Skin("voxel")),
        new("streak", "En série", "Utiliser Tily 5 jours d’affilée.", Rare, StatKind.BestStreak, 5, Skin("synthwave")),
        new("bookworm", "Rat de bibliothèque", "Faire lire 500 fichiers à vos agents.", Rare, StatKind.ReadUses, 500, Trail("rainbow")),
        new("architect", "Architecte", "Créer 50 panes.", Rare, StatKind.PanesCreated, 50, Trail("pixels")),
        new("frameByFrame", "Image par image", "Mener 100 tours d’agent jusqu’au bout.", Rare, StatKind.AgentTurns, 100, Animation("stopMotion")),
        new("whirlwind", "Tourbillon", "Avoir 3 agents au travail en même temps.", Rare, StatKind.ParallelAgents, 3, Animation("spin")),
        new("bigHead", "Grosse tête", "Atteindre 200 000 tokens de contexte.", Rare, StatKind.ContextPeak, 200_000, Animation("levitation")),
        new("sovereign", "Souverain", "Mener 1 000 tours d’agent jusqu’au bout.", Legendary, StatKind.AgentTurns, 1_000, Hat("crown")),
        new("regular", "Habitué", "Utiliser Tily 30 jours.", Legendary, StatKind.DaysUsed, 30, Face("pixelShades")),
        new("shootingStar", "Étoile filante", "Rencontrer un compagnon chromatique.", Legendary, StatKind.ShinyEncounters, 1, Skin("galaxy")),
        new("pillar", "Pilier", "Garder Tily ouvert 100 heures.", Legendary, StatKind.MinutesOpen, 6_000, Skin("neon")),
        new("tooReal", "Trop réel", "Caresser un compagnon 500 fois.", Legendary, StatKind.Pets, 500, Skin("realistic")),
        new("machine", "Machine", "Faire utiliser 10 000 outils à vos agents.", Legendary, StatKind.ToolUses, 10_000, Skin("mecha")),
        new("conductor", "Chef d’orchestre", "Avoir 5 agents au travail en même temps.", Legendary, StatKind.ParallelAgents, 5, Skin("hologram")),
        new("keyboardNinja", "Ninja du clavier", "Lancer 1 000 commandes depuis la palette.", Legendary, StatKind.PaletteCommands, 1_000, Animation("ninja")),
        new("multiverse", "Multivers", "Créer 50 worktrees depuis Tily.", Legendary, StatKind.WorktreesCreated, 50, Animation("teleport")),
        new("fiesta", "Fiesta", "Voir deux agents se taper dans la main 50 fois.", Legendary, StatKind.HighFives, 50, Animation("disco")),
        Noel("adventComplete", "Calendrier complet", "Ouvrir les 24 cases du calendrier de l’Avent.", Rare, StatKind.AdventDoors, 24),
        Noel("snowballFight", "Bataille rangée", "Lancer 100 boules de neige.", Rare, StatKind.Snowballs, 100),
        Noel("goodAsGold", "Sage comme une image", "Passer une journée de décembre sans erreur d’agent, avec au moins 5 tours menés jusqu’au bout.", Common, StatKind.ErrorFreeDays, 1),
        Noel("santasWorkshop", "Atelier du Père Noël", "Voir vos agents lancer 50 lutins le même jour.", Rare, StatKind.SubagentsInADay, 50),
        Noel("sageBeard", "Barbe de sage", "Atteindre 500 000 tokens de contexte pendant la saison de Noël.", Legendary, StatKind.SeasonContextPeak, 500_000),
        Noel("hoHoHotfix", "Ho ho hotfix", "Faire un commit le 24 décembre après 20 h.", Rare, StatKind.ChristmasEveCommits, 1),
        Noel("confectionersTruce", "Trêve des confiseurs", "Ne faire aucun push du 24 au 26 décembre.", Rare, StatKind.Truces, 1, true),
        Noel("helloSanta", "Bonjour Père Noël", "Saluer le traîneau du Père Noël d’un clic.", Common, StatKind.SleighGreetings, 1, true),
        Noel("firesideNook", "Coin du feu", "Passer 2 heures devant le fond Cheminée avec un agent au travail.", Rare, StatKind.FiresideMinutes, 120),
        Noel("cheers", "Trinquons", "Voir vos agents trinquer au chocolat chaud 20 fois.", Common, StatKind.HotChocolates, 20),
        Noel("fullSack", "Hotte pleine", "Ouvrir les 11 cadeaux du traîneau.", Legendary, StatKind.SleighGifts, 11)
    ];

    public static AchievementDefinitionModel? RewardingWith(CosmeticSlot slot, string id) => All.FirstOrDefault(achievement => achievement.Reward is { } reward && reward.Slot == slot && reward.Id == id);

    private static AchievementDefinitionModel Noel(string id, string name, string description, AchievementTier tier, StatKind stat, long goal, bool secret = false) =>
        new(id, name, description, tier, stat, goal, null, SeasonCalendar.EventId, secret);

    private static CosmeticRefModel Hat(string id) => new(CosmeticSlot.Hat, id);

    private static CosmeticRefModel Face(string id) => new(CosmeticSlot.Face, id);

    private static CosmeticRefModel Skin(string id) => new(CosmeticSlot.Skin, id);

    private static CosmeticRefModel Trail(string id) => new(CosmeticSlot.Trail, id);

    private static CosmeticRefModel Animation(string id) => new(CosmeticSlot.Animation, id);
}
