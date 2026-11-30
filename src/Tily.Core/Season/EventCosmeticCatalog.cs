using Tily.Core.Stats;

namespace Tily.Core.Season;

public sealed record EventCosmeticDefinitionModel(CosmeticSlot Slot, string Id, string Name, string Description, AchievementTier Tier, int? Day)
{
    public bool Exclusive => Day is null;
}

public static class EventCosmeticCatalog
{
    private const AchievementTier Common = AchievementTier.Common;
    private const AchievementTier Rare = AchievementTier.Rare;
    private const AchievementTier Legendary = AchievementTier.Legendary;

    public static readonly IReadOnlyList<EventCosmeticDefinitionModel> Advent =
    [
        new(CosmeticSlot.Hat, "santaHat", "Bonnet de Père Noël", "Rouge à bord blanc, pompon qui ballotte.", Common, 1),
        new(CosmeticSlot.Trail, "snowflakes", "Flocons", "Flocons qui tourbillonnent et fondent au sol.", Common, 2),
        new(CosmeticSlot.Face, "whiteBeard", "Barbe blanche", "Grande barbe frisée qui rebondit.", Common, 3),
        new(CosmeticSlot.Skin, "snowman", "Bonhomme de neige", "Boules de neige, boutons de charbon et nez carotte.", Common, 4),
        new(CosmeticSlot.Animation, "skating", "Patinage", "Glisse en arabesques sur sa surface.", Common, 5),
        new(CosmeticSlot.Hat, "elfHat", "Bonnet de lutin", "Pointu, vert, un grelot au bout.", Common, 6),
        new(CosmeticSlot.Face, "scarf", "Écharpe", "Tricot rayé dont les pans flottent.", Common, 7),
        new(CosmeticSlot.Skin, "gingerbread", "Pain d’épices", "Biscuit doré au glaçage blanc.", Common, 8),
        new(CosmeticSlot.Trail, "glitter", "Paillettes", "Paillettes dorées qui scintillent en retombant.", Common, 9),
        new(CosmeticSlot.Animation, "sledding", "Luge", "Dévale sa surface sur une petite luge.", Common, 10),
        new(CosmeticSlot.Hat, "reindeerAntlers", "Bois de renne", "Deux bois en velours sur un serre-tête.", Rare, 11),
        new(CosmeticSlot.Skin, "uglySweater", "Pull moche", "Tricot à motifs de rennes et de sapins.", Rare, 12),
        new(CosmeticSlot.Face, "reindeerNose", "Nez de renne lumineux", "Rouge, il s’allume dans le noir.", Rare, 13),
        new(CosmeticSlot.Trail, "garland", "Guirlande", "Ampoules colorées qui clignotent derrière lui.", Rare, 14),
        new(CosmeticSlot.Hat, "earmuffs", "Cache-oreilles", "Deux pompons duveteux reliés par un arceau.", Rare, 15),
        new(CosmeticSlot.Skin, "bauble", "Boule de sapin", "Verre brillant et reflets de la pièce.", Rare, 16),
        new(CosmeticSlot.Face, "frostyCheeks", "Joues gelées", "Joues rouges et petit nuage de buée.", Rare, 17),
        new(CosmeticSlot.Animation, "sleigh", "Traîneau", "Tiré par un renne miniature quand il file.", Rare, 18),
        new(CosmeticSlot.Skin, "iceCrystal", "Cristal de glace", "Facettes translucides qui réfractent la lumière.", Rare, 19),
        new(CosmeticSlot.Face, "skiGoggles", "Lunettes de ski", "Écran miroir aux reflets arc-en-ciel.", Legendary, 20),
        new(CosmeticSlot.Trail, "aurora", "Aurore", "Voile d’aurore boréale qui ondule derrière lui.", Legendary, 21),
        new(CosmeticSlot.Animation, "fireside", "Cheminée", "S’arrête parfois se réchauffer devant un petit feu.", Legendary, 22),
        new(CosmeticSlot.Skin, "giftWrap", "Papier cadeau", "Emballé, un gros nœud sur la tête.", Legendary, 23),
        new(CosmeticSlot.Hat, "hollyCrown", "Couronne de houx à bougies", "Houx, baies rouges et bougies allumées.", Legendary, 24)
    ];

    public static readonly IReadOnlyList<EventCosmeticDefinitionModel> Sleigh =
    [
        new(CosmeticSlot.Hat, "treeStar", "Étoile de sapin", "Étoile dorée qui rayonne au-dessus de lui.", Legendary, null),
        new(CosmeticSlot.Hat, "iceCrown", "Couronne de glace", "Pointes de glace qui scintillent.", Rare, null),
        new(CosmeticSlot.Face, "frostyMustache", "Moustache givrée", "Moustache blanche couverte de givre.", Rare, null),
        new(CosmeticSlot.Face, "snowflakeGlasses", "Lunettes flocon", "Deux flocons en guise de verres.", Rare, null),
        new(CosmeticSlot.Skin, "christmasSpirit", "Esprit de Noël", "Corps de lumière dorée, étincelles qui s’en échappent.", Legendary, null),
        new(CosmeticSlot.Skin, "windUpToy", "Jouet à remontoir", "Fer-blanc peint, clé qui tourne dans son dos.", Rare, null),
        new(CosmeticSlot.Skin, "blownGlass", "Verre soufflé", "Verre irisé, presque transparent.", Legendary, null),
        new(CosmeticSlot.Skin, "snowGlobe", "Boule à neige", "Dans un globe de verre où la neige tourbillonne quand on le secoue.", Legendary, null),
        new(CosmeticSlot.Trail, "shootingStars", "Étoiles filantes", "Étoiles qui filent en laissant un sillage.", Rare, null),
        new(CosmeticSlot.Trail, "giftRibbons", "Rubans de cadeau", "Rubans bouclés qui se déroulent derrière lui.", Rare, null),
        new(CosmeticSlot.Animation, "snowWhirl", "Tourbillon de neige", "Un tourbillon de neige l’emporte et le dépose plus loin.", Legendary, null)
    ];

    public static readonly IReadOnlyList<EventCosmeticDefinitionModel> All = [.. Advent, .. Sleigh];

    public static IEnumerable<string> IdsOf(CosmeticSlot slot) => All.Where(cosmetic => cosmetic.Slot == slot).Select(cosmetic => cosmetic.Id);

    public static EventCosmeticDefinitionModel? Find(CosmeticSlot slot, string id) => All.FirstOrDefault(cosmetic => cosmetic.Slot == slot && cosmetic.Id == id);

    public static EventCosmeticDefinitionModel OfDay(int day) => Advent.First(cosmetic => cosmetic.Day == day);
}
