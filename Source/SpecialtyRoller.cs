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
/// mod's own def). The categories still have to be ones the faction's tech level allows; this only makes them likelier.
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
    /// The categories a faction of this tech level can roll: those with an item at or below it. A faction cannot specialise in
    /// gear its era has no examples of, so tribes never become rifle experts.
    /// </summary>
    public static List<GearCategory> EligibleCategories(TechLevel tech) =>
        GearCategories.All.Where(c => GearClassifier.MinTech(c) is TechLevel min && min <= tech && BonusesFor(c).Any()).ToList();

    public static IEnumerable<CraftBonusDef> BonusesFor(GearCategory category) =>
        DefDatabase<CraftBonusDef>.AllDefsListForReading.Where(b => b.categories.Contains(category));

    /// <summary>
    /// The roll for a faction of the given tech level, or null when it is not a specialist. The seed makes it repeatable. When the
    /// faction's def carries <see cref="SpecialtyAffinityExtension"/>, its favoured categories are likelier among those the era
    /// allows: tribes lean to bows and blades, pirates to guns. A def without one rolls on tech level alone.
    /// </summary>
    public static SpecialtyRoll? Roll(TechLevel tech, int seed, FactionDef factionDef = null)
    {
        if (tech == TechLevel.Undefined || tech == TechLevel.Animal) return null;
        var eligible = EligibleCategories(tech);
        if (eligible.Count == 0) return null;
        var affinity = factionDef?.GetModExtension<SpecialtyAffinityExtension>();
        Rand.PushState(seed);
        try
        {
            if (!Rand.Chance(SpecialistChance)) return null;
            var category = eligible.RandomElementByWeight(c => affinity != null && affinity.favoured.Contains(c) ? affinity.weight : 1f);
            var bonus = BonusesFor(category).RandomElement();
            return new SpecialtyRoll(category, bonus, Rand.RangeInclusive(bonus.minPercent, bonus.maxPercent));
        }
        finally { Rand.PopState(); }
    }
}
