using RimWorld;
using Verse;

namespace MakersMark;

[DefOf]
public static class MakersMarkRelicDefOf
{
    public static ThingDef MakersMark_RelicPart;

    static MakersMarkRelicDefOf() { DefOfHelper.EnsureInitializedInCtor(typeof(MakersMarkRelicDefOf)); }
}

/// <summary>
/// The ancient relic part a master uses up to reforge a lost tradition, as a seal is used for a faction's. Parts are plain items
/// found in ancient dangers (1.7/Patches/RelicPartLoot.xml), so the colony's parts are the ones lying on the map, not forbidden.
/// </summary>
public static class RelicParts
{
    public static bool IsRelicPart(Thing thing) => thing != null && thing.def == MakersMarkRelicDefOf.MakersMark_RelicPart;

    /// <summary>How many relic parts lie in the colony's reach on the map, not forbidden.</summary>
    public static int Count(Map map)
    {
        var def = MakersMarkRelicDefOf.MakersMark_RelicPart;
        if (map == null || def == null) return 0;
        int total = 0;
        foreach (var t in map.listerThings.ThingsOfDef(def))
            if (!t.IsForbidden(Faction.OfPlayer)) total += t.stackCount;
        return total;
    }
}
