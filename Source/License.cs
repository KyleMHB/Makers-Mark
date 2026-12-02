using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MakersMark;

[DefOf]
public static class MakersMarkLicenseDefOf
{
    public static ThingDef MakersMark_License;

    static MakersMarkLicenseDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkLicenseDefOf)); }
}

public class CompProperties_License : CompProperties
{
    /// <summary>
    /// The chance that a quest reward from a specialist faction also holds that faction's license. Rolled once per generated
    /// reward. Tuned in the license's def; the trader's chance is on its stock generator (Patches/LicenseStock.xml).
    /// </summary>
    public float questRewardChance = 0.04f;

    public CompProperties_License() { compClass = typeof(CompLicense); }
}

/// <summary>
/// A license: a document that teaches the colony one faction's tradition. It holds a copy of the tradition, so it still works
/// after the faction is destroyed. Using it (see <see cref="CompUseEffect_LearnTradition"/>) learns the tradition and uses the
/// item up. The colony does not need a master to own a tradition; it is put on gear once a colony master crafts.
/// </summary>
public class CompLicense : ThingComp
{
    public Tradition tradition;

    public CompProperties_License Props => (CompProperties_License)props;

    public static CompLicense Of(Thing thing) => thing?.TryGetComp<CompLicense>();

    /// <summary>Makes a license for a copy of the tradition. Null when there is no tradition or the license def is missing.</summary>
    public static Thing Make(Tradition tradition)
    {
        if (tradition == null || MakersMarkLicenseDefOf.MakersMark_License == null) return null;
        var thing = ThingMaker.MakeThing(MakersMarkLicenseDefOf.MakersMark_License);
        var comp = Of(thing);
        if (comp == null) return null;
        comp.tradition = new Tradition
        {
            factionLoadId = tradition.factionLoadId, factionName = tradition.factionName, category = tradition.category,
            bonusDefName = tradition.bonusDefName, percent = tradition.percent, techLevel = tradition.techLevel,
        };
        return thing;
    }

    public override string TransformLabel(string label) =>
        tradition == null ? label : "MakersMark_LicenseLabel".Translate(tradition.factionName, tradition.category.Label()).Resolve();

    public override string CompInspectStringExtra() =>
        tradition == null ? null : "MakersMark_LicenseInspect".Translate(tradition.factionName, tradition.category.Label(), tradition.Describe()).Resolve();

    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        if (tradition == null) yield break;
        yield return new StatDrawEntry(StatCategoryDefOf.Basics, "MakersMark_LicenseStatLabel".Translate(), tradition.category.Label(),
            "MakersMark_LicenseStatDesc".Translate(tradition.factionName, tradition.Describe()), 4000);
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Deep.Look(ref tradition, "makersMarkLicenseTradition");
    }
}

/// <summary>
/// What using a license does. It only learns the tradition; the item is used up by the vanilla destroy-self effect after it (see
/// the def), not here. A license is used rather than consumed by the trade, because destroying a thing while it is being
/// bought breaks the trade.
/// </summary>
public class CompUseEffect_LearnTradition : CompUseEffect
{
    private CompLicense License => parent.TryGetComp<CompLicense>();

    public override AcceptanceReport CanBeUsedBy(Pawn p)
    {
        var tradition = License?.tradition;
        if (tradition == null) return false;
        if (ColonyTraditions.Current?.Knows(tradition) == true) return "MakersMark_LicenseKnown".Translate();
        return true;
    }

    public override void DoEffect(Pawn usedBy)
    {
        base.DoEffect(usedBy);
        var tradition = License?.tradition;
        if (tradition != null) ColonyTraditions.Current?.Learn(tradition);
    }
}
