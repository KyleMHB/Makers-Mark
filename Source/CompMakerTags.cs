using System.Collections.Generic;
using System.Linq;
using RimWorld;
using Verse;

namespace MakersMark;

public class CompProperties_MakerTags : CompProperties
{
    public CompProperties_MakerTags() { compClass = typeof(CompMakerTags); }
}

/// <summary>
/// The faction tradition tags an item carries, as a list so later features can hold several. A tag is a copy of the tradition
/// the item was made under, so it keeps working after the faction is gone. The tags change the item's stats through
/// <see cref="StatPart_MakerTag"/> and, for melee armour penetration, <see cref="Patch_VerbProperties_AdjustedArmorPenetration"/>.
/// </summary>
public class CompMakerTags : ThingComp
{
    private List<Tradition> tags = new List<Tradition>();

    // The tags' traits resolved once: stats are asked for far more often than tags change.
    private struct Resolved
    {
        public CraftBonusDef Bonus;
        public float Factor;
    }
    private List<Resolved> resolved;

    public IReadOnlyList<Tradition> Tags => tags;

    /// <summary>The item's tag comp, or null when the item cannot take tags (no quality, a unique or persona weapon, not gear).</summary>
    public static CompMakerTags Of(Thing thing) => (thing as ThingWithComps)?.GetComp<CompMakerTags>();

    /// <summary>
    /// Adds a copy of the tradition as a tag. Does nothing when the item already carries a tag of the same faction and
    /// category. Returns true when a tag was added.
    /// </summary>
    public bool Add(Tradition tradition)
    {
        if (tradition == null || tags.Any(t => t.SameAs(tradition))) return false;
        tags.Add(new Tradition
        {
            factionLoadId = tradition.factionLoadId,
            factionName = tradition.factionName,
            category = tradition.category,
            bonusDefName = tradition.bonusDefName,
            percent = tradition.percent,
            techLevel = tradition.techLevel,
        });
        resolved = null;
        return true;
    }

    /// <summary>
    /// The factor the item's tags put on <paramref name="stat"/>: 1 when none apply. <paramref name="wearer"/> selects the
    /// traits that change the pawn wearing the item (move speed, carrying capacity) rather than the item's own stats.
    /// </summary>
    public float FactorFor(StatDef stat, bool wearer)
    {
        float factor = 1f;
        foreach (var r in Resolve())
            if (r.Bonus.kind == BonusKind.Stat && r.Bonus.stat == stat && r.Bonus.wearer == wearer) factor *= r.Factor;
        return factor;
    }

    /// <summary>The factor the item's tags put on melee armour penetration: 1 when none apply.</summary>
    public float MeleePenetrationFactor()
    {
        float factor = 1f;
        foreach (var r in Resolve())
            if (r.Bonus.kind == BonusKind.MeleeArmorPenetration) factor *= r.Factor;
        return factor;
    }

    private List<Resolved> Resolve()
    {
        if (resolved != null) return resolved;
        var list = new List<Resolved>(tags.Count);
        foreach (var tag in tags)
        {
            var bonus = tag.Bonus;
            if (bonus != null) list.Add(new Resolved { Bonus = bonus, Factor = bonus.FactorAt(tag.percent) });
        }
        return resolved = list;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Collections.Look(ref tags, "makersMarkTags", LookMode.Deep);
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            tags ??= new List<Tradition>();
            resolved = null;
        }
    }

    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        // Under Maker Record's maker lines (4900 and up), in the same category.
        int priority = 4899;
        foreach (var tag in tags)
        {
            yield return new StatDrawEntry(StatCategoryDefOf.Basics, "MakersMark_TagLabel".Translate(),
                "MakersMark_TagValue".Translate(tag.factionName, tag.category.Label(), tag.Describe()).Resolve(),
                "MakersMark_TagDesc".Translate(tag.factionName), priority--);
        }
    }
}

/// <summary>Puts the tag comp on every weapon and piece of apparel that can take a tag, at startup.</summary>
[StaticConstructorOnStartup]
public static class MakerTagComps
{
    static MakerTagComps()
    {
        // In code, like Maker Record's own comp, so modded gear is covered. Unique and persona weapons and gear without a
        // quality are left out: they never take a tag.
        foreach (var def in DefDatabase<ThingDef>.AllDefsListForReading)
        {
            if (!typeof(ThingWithComps).IsAssignableFrom(def.thingClass) || !GearClassifier.TakesTags(def)) continue;
            def.comps ??= new List<CompProperties>();
            if (def.comps.Any(c => c.compClass == typeof(CompMakerTags))) continue;
            def.comps.Add(new CompProperties_MakerTags());
        }
    }
}
