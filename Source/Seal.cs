using System.Collections.Generic;
using RimWorld;
using Verse;

namespace MakersMark;

[DefOf]
public static class MakersMarkSealDefOf
{
    public static ThingDef MakersMark_Seal;
    public static DesignationDef MakersMark_Reforge;
    public static JobDef MakersMark_Reforge_Job;

    static MakersMarkSealDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkSealDefOf)); }
}

/// <summary>
/// Where seals come from besides trade, and how often (Defs/SealDefs.xml). Each chance is per event, 0 turns the source off.
/// The trader's chance is on its stock generator (Patches/SealStock.xml).
/// </summary>
public class CompProperties_Seal : CompProperties
{
    /// <summary>A quest reward from a specialist faction also holds some of its seals.</summary>
    public float questRewardChance = 0.08f;
    public IntRange questRewardCount = new IntRange(1, 2);

    /// <summary>A visiting non-hostile specialist faction leaves seals among its gifts: allies more often than the rest.</summary>
    public float giftChanceAlly = 0.35f;
    public float giftChanceFriendly = 0.12f;
    public IntRange giftCount = new IntRange(1, 2);

    /// <summary>A hostile specialist faction's roster master in a raid carries a seal; so does the strongest raider, its leader.</summary>
    public float hostileMasterCarryChance = 0.6f;
    public float hostileLeaderCarryChance = 0.25f;
    public IntRange carryCount = new IntRange(1, 2);

    /// <summary>A settlement of a specialist faction that the colony attacks holds some seals lying about.</summary>
    public float settlementDropChance = 0.6f;
    public IntRange settlementDropCount = new IntRange(1, 3);

    public CompProperties_Seal() { compClass = typeof(CompSeal); }
}

/// <summary>
/// A faction seal: remembers which faction it is for (as plain values, so it works after the faction is gone) and only stacks
/// with seals of the same faction. Make seals with <see cref="FactionSeals.Make(Faction, int)"/>.
/// </summary>
public class CompSeal : ThingComp
{
    public int factionLoadId;
    public string factionName;

    public static CompSeal Of(Thing thing) => thing?.TryGetComp<CompSeal>();

    public override string TransformLabel(string label) =>
        factionName == null ? label : "MakersMark_SealLabel".Translate(factionName).Resolve();

    public override string CompInspectStringExtra() =>
        factionName == null ? null : "MakersMark_SealInspect".Translate(factionName).Resolve();

    public override IEnumerable<StatDrawEntry> SpecialDisplayStats()
    {
        if (factionName == null) yield break;
        yield return new StatDrawEntry(StatCategoryDefOf.Basics, "MakersMark_SealStatLabel".Translate(), factionName,
            "MakersMark_SealStatDesc".Translate(factionName), 4000);
    }

    public override bool AllowStackWith(Thing other) => Of(other)?.factionLoadId == factionLoadId;

    public override void PostSplitOff(Thing piece)
    {
        base.PostSplitOff(piece);
        var comp = Of(piece);
        if (comp == null) return;
        comp.factionLoadId = factionLoadId;
        comp.factionName = factionName;
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref factionLoadId, "makersMarkSealFactionId");
        Scribe_Values.Look(ref factionName, "makersMarkSealFactionName");
    }
}

/// <summary>
/// The one place a faction seal is made. Every source (traders now; quests, gifts and drops later) calls <see cref="Make(Faction, int)"/>.
/// </summary>
public static class FactionSeals
{
    /// <summary>A stack of seals for the faction (up to the stack limit). Null when the seal def is missing.</summary>
    public static Thing Make(Faction faction, int count = 1) => faction == null ? null : Make(faction.loadID, faction.Name, count);

    public static Thing Make(int factionLoadId, string factionName, int count = 1)
    {
        var def = MakersMarkSealDefOf.MakersMark_Seal;
        if (def == null) return null;
        var thing = ThingMaker.MakeThing(def);
        var comp = CompSeal.Of(thing);
        if (comp == null) return null;
        comp.factionLoadId = factionLoadId;
        comp.factionName = factionName;
        thing.stackCount = System.Math.Max(1, System.Math.Min(count, def.stackLimit));
        return thing;
    }

    /// <summary>The faction a seal is for, or -1 when the thing is not a seal.</summary>
    public static int FactionOf(Thing seal) => CompSeal.Of(seal)?.factionLoadId ?? -1;

    public static bool IsSealOf(Thing thing, int factionLoadId) => thing != null && CompSeal.Of(thing) is { } c && c.factionLoadId == factionLoadId;

    /// <summary>How many seals of the faction lie in the colony's reach on the map, not forbidden.</summary>
    public static int Count(Map map, int factionLoadId)
    {
        int total = 0;
        if (map == null || MakersMarkSealDefOf.MakersMark_Seal == null) return 0;
        foreach (var t in map.listerThings.ThingsOfDef(MakersMarkSealDefOf.MakersMark_Seal))
            if (!t.IsForbidden(Faction.OfPlayer) && IsSealOf(t, factionLoadId)) total += t.stackCount;
        return total;
    }
}

/// <summary>A friendly specialist faction's trader sometimes sells a few of its seals.</summary>
public class StockGenerator_Seal : StockGenerator_Specialist
{
    /// <summary>How many seals the trader has when it offers any.</summary>
    public IntRange sealCount = new IntRange(1, 3);

    protected override ThingDef StockDef => MakersMarkSealDefOf.MakersMark_Seal;

    protected override IEnumerable<Thing> MakeStock(Faction faction, Tradition specialty)
    {
        if (faction.HostileTo(Faction.OfPlayer)) yield break;
        yield return FactionSeals.Make(faction, sealCount.RandomInRange);
    }
}
