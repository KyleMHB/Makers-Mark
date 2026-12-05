using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MakersMark;

/// <summary>What a roll chose. Plain values, so the roll is easy to call from a test.</summary>
public readonly struct SpecialtyRoll
{
    public readonly GearCategory Category;
    public readonly CraftBonusDef Bonus;
    public readonly int Percent;

    public SpecialtyRoll(GearCategory category, CraftBonusDef bonus, int percent)
    {
        Category = category;
        Bonus = bonus;
        Percent = percent;
    }
}

/// <summary>
/// The kind of gear a faction type is known for, put on a FactionDef (Patches/SpecialtyAffinity.xml for the vanilla ones, or a
/// mod's own def). The categories still have to be ones the faction's tech level allows; this only makes them likelier. A
/// faction without one has its leaning worked out from the gear its pawn kinds carry (see <see cref="SpecialtyRoller"/>), and
/// rolls on tech level alone when that finds nothing. An extension always replaces the worked-out leaning.
/// </summary>
public class SpecialtyAffinityExtension : DefModExtension
{
    public List<GearCategory> favoured = new List<GearCategory>();

    /// <summary>How many times likelier a favoured category is than any other the era allows.</summary>
    public float weight = 4f;
}

/// <summary>Rolls whether a faction is a specialist, in what, and with which trait. Pure: the same inputs give the same roll.</summary>
public static class SpecialtyRoller
{
    /// <summary>The share of factions that become specialists.</summary>
    public const float SpecialistChance = 0.6f;

    /// <summary>
    /// A category with this many items or more at a tech level is at full odds; one with fewer is likelier in proportion, so a
    /// medieval faction rarely specialises in the two or three guns a mod files at its era.
    /// </summary>
    public const int FullOddsItems = 5;

    /// <summary>The most a pawn kind's gear tilts a faction without an affinity extension: as likely as the extension's default.</summary>
    public const float InferredMaxWeight = 4f;

    // What a tech level offers in each category: the items a trait can change and the traits that change at least one of them.
    // Defs do not change in play, so each level is worked out once.
    private sealed class Offer
    {
        public int Items;
        public List<CraftBonusDef> Bonuses;
    }
    private static readonly Dictionary<TechLevel, Dictionary<GearCategory, Offer>> offers = new Dictionary<TechLevel, Dictionary<GearCategory, Offer>>();
    private static readonly Dictionary<(FactionDef, TechLevel), Dictionary<GearCategory, float>> inferred = new Dictionary<(FactionDef, TechLevel), Dictionary<GearCategory, float>>();

    /// <summary>
    /// The categories a faction of this tech level can roll: those with an item at or below it that one of the category's traits
    /// changes. A faction cannot specialise in gear its era has no examples of, so tribes never become rifle experts.
    /// </summary>
    public static List<GearCategory> EligibleCategories(TechLevel tech) =>
        GearCategories.All.Where(c => GearClassifier.MinTech(c) is TechLevel min && min <= tech && OfferAt(tech, c).Bonuses.Count > 0).ToList();

    public static IEnumerable<CraftBonusDef> BonusesFor(GearCategory category) =>
        DefDatabase<CraftBonusDef>.AllDefsListForReading.Where(b => b.categories.Contains(category));

    /// <summary>
    /// The roll for a faction of the given tech level, or null when it is not a specialist. The seed makes it repeatable. A
    /// category with few items at the faction's tech level is rarer (<see cref="FullOddsItems"/>), and the faction's leaning
    /// makes some likelier among those the era allows: its def's <see cref="SpecialtyAffinityExtension"/>, otherwise what its
    /// pawn kinds carry (<see cref="AffinityWeight"/>). The trait is one that changes at least one item of the category there.
    /// </summary>
    public static SpecialtyRoll? Roll(TechLevel tech, int seed, FactionDef factionDef = null)
    {
        if (tech == TechLevel.Undefined || tech == TechLevel.Animal) return null;
        var eligible = EligibleCategories(tech);
        if (eligible.Count == 0) return null;
        // Weights are worked out before the seeded state is pushed, so filling a cache never draws from it.
        var weights = eligible.ToDictionary(c => c, c => AffinityWeight(factionDef, tech, c) * Clamp(OfferAt(tech, c).Items) / FullOddsItems);
        Rand.PushState(seed);
        try
        {
            if (!Rand.Chance(SpecialistChance)) return null;
            var category = eligible.RandomElementByWeight(c => weights[c]);
            var bonus = OfferAt(tech, category).Bonuses.RandomElement();
            return new SpecialtyRoll(category, bonus, Rand.RangeInclusive(bonus.minPercent, bonus.maxPercent));
        }
        finally { Rand.PopState(); }
    }

    private static float Clamp(int items) => items < 1 ? 1 : items > FullOddsItems ? FullOddsItems : items;

    private static Offer OfferAt(TechLevel tech, GearCategory category)
    {
        if (!offers.TryGetValue(tech, out var byCategory)) offers[tech] = byCategory = new Dictionary<GearCategory, Offer>();
        if (byCategory.TryGetValue(category, out var offer)) return offer;
        var bonuses = BonusesFor(category).ToList();
        // Animal-level items are left out, as GearClassifier.MinTech leaves them out of the era rule.
        var items = GearClassifier.DefsIn(category)
            .Where(d => GearClassifier.AtOrBelow(d, tech) && GearClassifier.TechOf(d) != TechLevel.Animal && bonuses.Any(b => b.HasEffectOn(d)))
            .ToList();
        offer = new Offer { Items = items.Count, Bonuses = bonuses.Where(b => items.Any(b.HasEffectOn)).ToList() };
        byCategory[category] = offer;
        return offer;
    }

    /// <summary>
    /// How much likelier the faction is to specialise in the category than in one it has no leaning to (1). The def's
    /// <see cref="SpecialtyAffinityExtension"/> wins when it has one. Otherwise the leaning is the gear its pawn kinds can carry:
    /// per category, the items at or below the tech level whose weapon or apparel tags a pawn kind of the faction lists. The
    /// most-carried weapon category and the most-carried apparel category each reach <see cref="InferredMaxWeight"/>, the rest
    /// in proportion. A def with no pawn kinds, or whose kinds match nothing, has no leaning.
    /// </summary>
    public static float AffinityWeight(FactionDef factionDef, TechLevel tech, GearCategory category)
    {
        if (factionDef == null) return 1f;
        var affinity = factionDef.GetModExtension<SpecialtyAffinityExtension>();
        if (affinity != null) return affinity.favoured.Contains(category) ? affinity.weight : 1f;
        var key = (factionDef, tech);
        if (!inferred.TryGetValue(key, out var weights)) inferred[key] = weights = Infer(factionDef, tech);
        return weights.TryGetValue(category, out var weight) ? weight : 1f;
    }

    private static Dictionary<GearCategory, float> Infer(FactionDef factionDef, TechLevel tech)
    {
        var kinds = new HashSet<PawnKindDef>();
        if (factionDef.pawnGroupMakers != null)
            foreach (var maker in factionDef.pawnGroupMakers)
                foreach (var list in new[] { maker.options, maker.traders, maker.carriers, maker.guards })
                    if (list != null)
                        foreach (var option in list)
                            if (option?.kind != null) kinds.Add(option.kind);
        if (factionDef.basicMemberKind != null) kinds.Add(factionDef.basicMemberKind);
        if (factionDef.fixedLeaderKinds != null)
            foreach (var kind in factionDef.fixedLeaderKinds)
                if (kind != null) kinds.Add(kind);

        var weaponTags = new HashSet<string>();
        var apparelTags = new HashSet<string>();
        foreach (var kind in kinds)
        {
            if (kind.weaponTags != null) weaponTags.UnionWith(kind.weaponTags);
            if (kind.apparelTags != null) apparelTags.UnionWith(kind.apparelTags);
        }

        var counts = new Dictionary<GearCategory, int>();
        if (weaponTags.Count > 0 || apparelTags.Count > 0)
            foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
            {
                if (!GearClassifier.TakesTags(def) || !GearClassifier.AtOrBelow(def, tech)) continue;
                var category = GearClassifier.Classify(def);
                var tags = category.IsWeapon() ? def.weaponTags : def.apparel?.tags;
                var wanted = category.IsWeapon() ? weaponTags : apparelTags;
                if (tags != null && tags.Any(wanted.Contains)) counts[category] = counts.TryGetValue(category, out var n) ? n + 1 : 1;
            }

        // Weapons and apparel are scaled apart, so a faction's main weapon and main wear both stand out, however many more
        // apparel defs a mod list has than weapon defs.
        var weights = new Dictionary<GearCategory, float>();
        int maxWeapon = counts.Where(kv => kv.Key.IsWeapon()).Select(kv => kv.Value).DefaultIfEmpty(0).Max();
        int maxApparel = counts.Where(kv => kv.Key.IsApparel()).Select(kv => kv.Value).DefaultIfEmpty(0).Max();
        foreach (var kv in counts)
        {
            int max = kv.Key.IsWeapon() ? maxWeapon : maxApparel;
            weights[kv.Key] = 1f + (InferredMaxWeight - 1f) * kv.Value / max;
        }
        return weights;
    }
}
